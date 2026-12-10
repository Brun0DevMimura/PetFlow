using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;
using PetFlow.Infrastructure.Services;
using PetFlow.Shared.DTOs.Appointments;
using PetFlow.Shared.Utils;
using Xunit;

namespace PetFlow.UnitTests.Services
{
    public class OperationsWave5Tests
    {
        [Fact]
        public void HomeCareHelper_ShouldCalculateTravelCostAndHaversineDistance()
        {
            var costRoundTrip = HomeCareHelper.CalculateTravelCost(distanceKm: 5m, costPerKm: 2.5m, fixedFee: 10m, roundTrip: true);
            costRoundTrip.Should().Be(35m); // 10 + (5*2 * 2.5)

            var costOneWay = HomeCareHelper.CalculateTravelCost(distanceKm: 5m, costPerKm: 2.5m, fixedFee: 10m, roundTrip: false);
            costOneWay.Should().Be(22.5m); // 10 + (5 * 2.5)

            // Av. Paulista (-23.5614, -46.6559) -> Parque Ibirapuera (-23.5874, -46.6576) (~2.9km direto * 1.3 ≈ 3.7km)
            var km = HomeCareHelper.CalculateHaversineRoadKm(-23.5614, -46.6559, -23.5874, -46.6576);
            km.Should().BeGreaterThan(3m).And.BeLessThan(5m);

            var dirUrl = HomeCareHelper.BuildGoogleMapsDirectionsUrl("Av. Paulista, 1000", "Parque Ibirapuera");
            dirUrl.Should().Contain("google.com/maps/dir");
        }

        [Fact]
        public async Task AppointmentService_ShouldApplyServiceTypeDefaults_AndFreezePercentageCommissionOnComplete()
        {
            var tenantId = Guid.NewGuid();
            var currentUserMock = new Mock<ICurrentUserService>();
            currentUserMock.Setup(u => u.TenantId).Returns(tenantId);
            currentUserMock.Setup(u => u.UserId).Returns("prof-pct");

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase($"Wave5Pct_{Guid.NewGuid()}")
                .Options;

            using var context = new PetFlowDbContext(options, currentUserMock.Object);
            var tenant = new Tenant { Id = tenantId, Name = "Studio Wave5", Active = true };
            var prof = new ApplicationUser
            {
                Id = "prof-pct",
                TenantId = tenantId,
                FullName = "Dra. Ana",
                CommissionType = CommissionType.Percentage,
                CommissionValue = 40m
            };
            var serviceType = new ServiceType
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Home Care Fisio",
                DefaultDurationMinutes = 60,
                DefaultPrice = 200m,
                IsHomeCareDefault = true,
                ColorHex = "#D97706"
            };
            var patient = new Patient { Id = Guid.NewGuid(), TenantId = tenantId, FullName = "Carlos", Phone = "11988887777" };

            context.Tenants.Add(tenant);
            context.Users.Add(prof);
            context.ServiceTypes.Add(serviceType);
            context.Patients.Add(patient);
            await context.SaveChangesAsync();

            var service = new AppointmentService(
                context,
                new Mock<IGoogleCalendarService>().Object,
                currentUserMock.Object,
                new Mock<ILogger<AppointmentService>>().Object,
                new Mock<IAuditLogService>().Object);

            var created = await service.CreateAsync(new CreateAppointmentDto
            {
                PatientId = patient.Id,
                ProfessionalId = prof.Id,
                Start = new DateTime(2026, 12, 5, 10, 0, 0),
                End = new DateTime(2026, 12, 5, 11, 0, 0),
                ServiceTypeId = serviceType.Id,
                HomeCareAddress = "Rua Teste, 123",
                HomeCareDistanceKm = 6m,
                HomeCareTravelCost = 24m
            });

            created.IsHomeCare.Should().BeTrue();
            created.ServicePrice.Should().Be(200m);
            created.ServiceTypeName.Should().Be("Home Care Fisio");
            created.HomeCareTravelCost.Should().Be(24m);

            var updated = await service.UpdateAsync(new UpdateAppointmentDto
            {
                Id = created.Id,
                PatientId = patient.Id,
                ProfessionalId = prof.Id,
                Start = created.Start,
                End = created.End,
                Status = AppointmentStatus.Completed,
                ServiceTypeId = serviceType.Id,
                ServicePrice = 200m,
                IsHomeCare = true,
                HomeCareAddress = "Rua Teste, 123",
                HomeCareDistanceKm = 6m,
                HomeCareTravelCost = 24m
            });

            updated.CommissionAmount.Should().Be(80m); // 40% de R$ 200
        }

        [Fact]
        public async Task AppointmentService_ShouldFreezeFixedCommission_AndClearWhenReverted()
        {
            var tenantId = Guid.NewGuid();
            var currentUserMock = new Mock<ICurrentUserService>();
            currentUserMock.Setup(u => u.TenantId).Returns(tenantId);
            currentUserMock.Setup(u => u.UserId).Returns("prof-fix");

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase($"Wave5Fix_{Guid.NewGuid()}")
                .Options;

            using var context = new PetFlowDbContext(options, currentUserMock.Object);
            var tenant = new Tenant { Id = tenantId, Name = "Studio Wave5 Fix", Active = true };
            var prof = new ApplicationUser
            {
                Id = "prof-fix",
                TenantId = tenantId,
                FullName = "Dr. Bruno",
                CommissionType = CommissionType.FixedPerSession,
                CommissionValue = 55m
            };
            var patient = new Patient { Id = Guid.NewGuid(), TenantId = tenantId, FullName = "Julia", Phone = "11977776666" };

            context.Tenants.Add(tenant);
            context.Users.Add(prof);
            context.Patients.Add(patient);
            await context.SaveChangesAsync();

            var service = new AppointmentService(
                context,
                new Mock<IGoogleCalendarService>().Object,
                currentUserMock.Object,
                new Mock<ILogger<AppointmentService>>().Object,
                new Mock<IAuditLogService>().Object);

            var created = await service.CreateAsync(new CreateAppointmentDto
            {
                PatientId = patient.Id,
                ProfessionalId = prof.Id,
                Start = new DateTime(2026, 12, 6, 14, 0, 0),
                End = new DateTime(2026, 12, 6, 15, 0, 0)
            });

            var completed = await service.UpdateAsync(new UpdateAppointmentDto
            {
                Id = created.Id,
                PatientId = patient.Id,
                ProfessionalId = prof.Id,
                Start = created.Start,
                End = created.End,
                Status = AppointmentStatus.Completed
            });

            completed.CommissionAmount.Should().Be(55m);

            var reverted = await service.UpdateAsync(new UpdateAppointmentDto
            {
                Id = created.Id,
                PatientId = patient.Id,
                ProfessionalId = prof.Id,
                Start = created.Start,
                End = created.End,
                Status = AppointmentStatus.Scheduled
            });

            reverted.CommissionAmount.Should().BeNull();
        }
    }
}
