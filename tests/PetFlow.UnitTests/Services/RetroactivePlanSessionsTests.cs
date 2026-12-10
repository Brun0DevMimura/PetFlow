using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;
using PetFlow.Infrastructure.Services;
using PetFlow.Shared.DTOs.Plans;
using PetFlow.Shared.Utils;
using Xunit;

namespace PetFlow.UnitTests.Services
{
    public class RetroactivePlanSessionsTests
    {
        private (PetFlowDbContext db, Mock<ICurrentUserService> userMock, Guid tenantId) CreateDbContext(string dbName)
        {
            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase(databaseName: dbName)
                .Options;

            var tenantId = Guid.NewGuid();
            var mockUserService = new Mock<ICurrentUserService>();
            mockUserService.Setup(s => s.TenantId).Returns(tenantId);
            mockUserService.Setup(s => s.UserId).Returns("test-user");

            var db = new PetFlowDbContext(options, mockUserService.Object);
            return (db, mockUserService, tenantId);
        }

        [Fact]
        public void PlanExpirationHelper_Should_Classify_Expired_When_Sessions_Exhausted()
        {
            // Act
            var result = PlanExpirationHelper.Evaluate(
                endDate: DateTime.Today.AddDays(10),
                totalSessions: 4,
                usedSessions: 4,
                active: true);

            // Assert
            result.Status.Should().Be(PlanExpirationStatus.Expired);
            result.Label.Should().Be("Sessões esgotadas");
            result.IsExpired.Should().BeTrue();
            result.SessionsRemaining.Should().Be(0);
        }

        [Fact]
        public void PlanExpirationHelper_Should_Classify_Critical_When_Expiring_Today_Or_Tomorrow()
        {
            // Act
            var todayResult = PlanExpirationHelper.Evaluate(
                endDate: DateTime.Today,
                totalSessions: 4,
                usedSessions: 2,
                active: true);

            var tomorrowResult = PlanExpirationHelper.Evaluate(
                endDate: DateTime.Today.AddDays(1),
                totalSessions: 4,
                usedSessions: 2,
                active: true);

            // Assert
            todayResult.Status.Should().Be(PlanExpirationStatus.Critical);
            todayResult.Label.Should().Be("Vence hoje!");
            todayResult.DaysRemaining.Should().Be(0);

            tomorrowResult.Status.Should().Be(PlanExpirationStatus.Critical);
            tomorrowResult.Label.Should().Be("Vence amanhã");
            tomorrowResult.DaysRemaining.Should().Be(1);
        }

        [Fact]
        public async Task AddPatientPlanAsync_Should_Respect_Initial_UsedSessions()
        {
            var (db, userMock, tenantId) = CreateDbContext(Guid.NewGuid().ToString());
            var service = new PlanService(db, userMock.Object);

            var plan = new Plan
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Pilates 2x Semana",
                Price = 300,
                DefaultSessionsCount = 8
            };
            db.Plans.Add(plan);
            await db.SaveChangesAsync();

            var patientId = Guid.NewGuid();

            var dto = new CreatePatientPlanDto
            {
                PatientId = patientId,
                PlanId = plan.Id,
                Price = 300,
                TotalSessions = 8,
                UsedSessions = 3, // Cadastrado com 3 sessões já realizadas!
                StartDate = DateTime.UtcNow.AddMonths(-1),
                EndDate = DateTime.UtcNow
            };

            // Act
            var patientPlanId = await service.AddPatientPlanAsync(dto);

            // Assert
            var saved = await db.PatientPlans.FindAsync(patientPlanId);
            saved.Should().NotBeNull();
            saved!.UsedSessions.Should().Be(3);
            saved.TotalSessions.Should().Be(8);
        }

        [Fact]
        public async Task RenewPatientPlanAsync_Should_CarryOver_Sessions_When_Requested()
        {
            var (db, userMock, tenantId) = CreateDbContext(Guid.NewGuid().ToString());
            var service = new PlanService(db, userMock.Object);

            var plan = new Plan
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Pilates Mensal",
                Price = 250,
                DefaultSessionsCount = 4
            };
            db.Plans.Add(plan);

            var oldPlan = new PatientPlan
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PatientId = Guid.NewGuid(),
                PlanId = plan.Id,
                Price = 250,
                TotalSessions = 4,
                UsedSessions = 2, // Sobraram 2 sessões
                StartDate = DateTime.UtcNow.AddMonths(-1),
                EndDate = DateTime.UtcNow.AddDays(-1),
                Active = true
            };
            db.PatientPlans.Add(oldPlan);
            await db.SaveChangesAsync();

            var renewDto = new RenewPatientPlanDto
            {
                CurrentPatientPlanId = oldPlan.Id,
                StartDate = DateTime.UtcNow,
                EndDate = DateTime.UtcNow.AddMonths(1),
                Price = 250,
                TotalSessions = 4,
                UsedSessions = 0,
                DeactivatePreviousPlan = true,
                CarryOverRemainingSessions = true // Transfere as 2 sessões remanescentes
            };

            // Act
            var newPlanId = await service.RenewPatientPlanAsync(renewDto);

            // Assert
            var oldPlanUpdated = await db.PatientPlans.FindAsync(oldPlan.Id);
            oldPlanUpdated!.Active.Should().BeFalse();

            var newPlan = await db.PatientPlans.FindAsync(newPlanId);
            newPlan.Should().NotBeNull();
            newPlan!.Active.Should().BeTrue();
            newPlan.TotalSessions.Should().Be(6); // 4 novas + 2 remanescentes
            newPlan.UsedSessions.Should().Be(0);
        }

        [Fact]
        public async Task CheckRetroactiveSessionsAsync_Should_Count_Only_Completed_And_Absent_In_Period()
        {
            var (db, userMock, tenantId) = CreateDbContext(Guid.NewGuid().ToString());
            var service = new PlanService(db, userMock.Object);
            var patientId = Guid.NewGuid();

            var baseDate = DateTime.Today.AddDays(-20);

            // 1. Concluído no período -> deve contar
            db.Appointments.Add(new Appointment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PatientId = patientId,
                Start = DateTime.SpecifyKind(baseDate.AddDays(2).AddHours(10), DateTimeKind.Utc),
                End = DateTime.SpecifyKind(baseDate.AddDays(2).AddHours(11), DateTimeKind.Utc),
                Status = AppointmentStatus.Completed
            });

            // 2. Falta no período -> deve contar
            db.Appointments.Add(new Appointment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PatientId = patientId,
                Start = DateTime.SpecifyKind(baseDate.AddDays(5).AddHours(14), DateTimeKind.Utc),
                End = DateTime.SpecifyKind(baseDate.AddDays(5).AddHours(15), DateTimeKind.Utc),
                Status = AppointmentStatus.Absent
            });

            // 3. Agendado futuro no período -> NÃO deve contar
            db.Appointments.Add(new Appointment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PatientId = patientId,
                Start = DateTime.SpecifyKind(baseDate.AddDays(8).AddHours(14), DateTimeKind.Utc),
                End = DateTime.SpecifyKind(baseDate.AddDays(8).AddHours(15), DateTimeKind.Utc),
                Status = AppointmentStatus.Scheduled
            });

            // 4. Cancelado no período -> NÃO deve contar
            db.Appointments.Add(new Appointment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PatientId = patientId,
                Start = DateTime.SpecifyKind(baseDate.AddDays(9).AddHours(14), DateTimeKind.Utc),
                End = DateTime.SpecifyKind(baseDate.AddDays(9).AddHours(15), DateTimeKind.Utc),
                Status = AppointmentStatus.Canceled
            });

            // 5. Concluído FORA do período -> NÃO deve contar
            db.Appointments.Add(new Appointment
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PatientId = patientId,
                Start = DateTime.SpecifyKind(baseDate.AddDays(-5).AddHours(10), DateTimeKind.Utc),
                End = DateTime.SpecifyKind(baseDate.AddDays(-5).AddHours(11), DateTimeKind.Utc),
                Status = AppointmentStatus.Completed
            });

            await db.SaveChangesAsync();

            // Act
            var checkResult = await service.CheckRetroactiveSessionsAsync(patientId, baseDate, baseDate.AddDays(15));

            // Assert
            checkResult.CompletedOrAbsentCount.Should().Be(2);
            checkResult.Sessions.Should().HaveCount(2);
        }
    }
}
