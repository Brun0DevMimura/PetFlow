using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Moq;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Domain.Enums;
using PetFlow.Infrastructure.Data;
using PetFlow.Infrastructure.Services;
using PetFlow.Shared.DTOs.Appointments;
using Xunit;

namespace PetFlow.UnitTests.Services
{
    public class AppointmentServiceTests
    {
        private static (PetFlowDbContext context, AppointmentService service, Guid tenantId, Patient patient) CreateSut()
        {
            var tenantId = Guid.NewGuid();
            var currentUserMock = new Mock<ICurrentUserService>();
            currentUserMock.Setup(u => u.TenantId).Returns(tenantId);
            currentUserMock.Setup(u => u.UserId).Returns("prof-1");

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase($"ApptTests_{Guid.NewGuid()}")
                .Options;

            var context = new PetFlowDbContext(options, currentUserMock.Object);
            var tenant = new Tenant { Id = tenantId, Name = "Studio Teste", Active = true };
            var patient = new Patient { Id = Guid.NewGuid(), TenantId = tenantId, FullName = "Maria Silva", Phone = "11999990000" };
            context.Tenants.Add(tenant);
            context.Patients.Add(patient);
            context.SaveChanges();

            var calendarMock = new Mock<IGoogleCalendarService>();
            var loggerMock = new Mock<ILogger<AppointmentService>>();
            var auditMock = new Mock<IAuditLogService>();

            var service = new AppointmentService(
                context,
                calendarMock.Object,
                currentUserMock.Object,
                loggerMock.Object,
                auditMock.Object);

            return (context, service, tenantId, patient);
        }

        [Fact]
        public async Task CreateAsync_ShouldPreserveUnspecifiedDateTimeKind_AndSetTenantId()
        {
            var (context, service, tenantId, patient) = CreateSut();
            var start = new DateTime(2026, 12, 1, 9, 0, 0, DateTimeKind.Utc);
            var end = new DateTime(2026, 12, 1, 10, 0, 0, DateTimeKind.Utc);

            var created = await service.CreateAsync(new CreateAppointmentDto
            {
                PatientId = patient.Id,
                ProfessionalId = "prof-1",
                Start = start,
                End = end,
                Notes = "Aula de Pilates"
            });

            created.Should().NotBeNull();
            created.Start.Hour.Should().Be(9);
            created.Status.Should().Be(AppointmentStatus.Scheduled);

            var persisted = await context.Appointments.FirstAsync(a => a.Id == created.Id);
            persisted.TenantId.Should().Be(tenantId);
            persisted.Start.Kind.Should().Be(DateTimeKind.Unspecified);
        }

        [Fact]
        public async Task UpdateAsync_ToCompleted_AndAbsent_ShouldPersistExpectedStatuses()
        {
            var (context, service, _, patient) = CreateSut();
            var start = new DateTime(2026, 12, 2, 14, 0, 0);
            var end = new DateTime(2026, 12, 2, 15, 0, 0);

            var created = await service.CreateAsync(new CreateAppointmentDto
            {
                PatientId = patient.Id,
                ProfessionalId = "prof-1",
                Start = start,
                End = end
            });

            var completed = await service.UpdateAsync(new UpdateAppointmentDto
            {
                Id = created.Id,
                PatientId = patient.Id,
                ProfessionalId = "prof-1",
                Start = start,
                End = end,
                Status = AppointmentStatus.Completed
            });
            completed.Status.Should().Be(AppointmentStatus.Completed);

            var absent = await service.UpdateAsync(new UpdateAppointmentDto
            {
                Id = created.Id,
                PatientId = patient.Id,
                ProfessionalId = "prof-1",
                Start = start,
                End = end,
                Status = AppointmentStatus.Absent
            });
            absent.Status.Should().Be(AppointmentStatus.Absent);

            var incomplete = await service.UpdateAsync(new UpdateAppointmentDto
            {
                Id = created.Id,
                PatientId = patient.Id,
                ProfessionalId = "prof-1",
                Start = start,
                End = end,
                Status = AppointmentStatus.Incomplete
            });
            incomplete.Status.Should().Be(AppointmentStatus.Incomplete);
        }

        [Fact]
        public async Task UpdateAsync_Reschedule_ShouldTrackOriginalStartAndRescheduledCount()
        {
            var (context, service, _, patient) = CreateSut();
            var originalStart = new DateTime(2026, 12, 3, 10, 0, 0);
            var originalEnd = new DateTime(2026, 12, 3, 11, 0, 0);

            var created = await service.CreateAsync(new CreateAppointmentDto
            {
                PatientId = patient.Id,
                ProfessionalId = "prof-1",
                Start = originalStart,
                End = originalEnd
            });

            var newStart = new DateTime(2026, 12, 4, 16, 0, 0);
            var newEnd = new DateTime(2026, 12, 4, 17, 0, 0);

            var updated = await service.UpdateAsync(new UpdateAppointmentDto
            {
                Id = created.Id,
                PatientId = patient.Id,
                ProfessionalId = "prof-1",
                Start = newStart,
                End = newEnd,
                Status = AppointmentStatus.Scheduled
            });

            var persisted = await context.Appointments.FirstAsync(a => a.Id == created.Id);
            persisted.Start.Should().Be(newStart);
            persisted.OriginalStart.Should().Be(originalStart);
            persisted.RescheduledCount.Should().BeGreaterThanOrEqualTo(1);
            updated.Start.Should().Be(newStart);
        }

        [Fact]
        public async Task GetByDateRangeAsync_ShouldReturnOnlyAppointmentsInsideRange()
        {
            var (_, service, _, patient) = CreateSut();

            await service.CreateAsync(new CreateAppointmentDto
            {
                PatientId = patient.Id,
                ProfessionalId = "prof-1",
                Start = new DateTime(2026, 12, 10, 9, 0, 0),
                End = new DateTime(2026, 12, 10, 10, 0, 0)
            });

            await service.CreateAsync(new CreateAppointmentDto
            {
                PatientId = patient.Id,
                ProfessionalId = "prof-1",
                Start = new DateTime(2026, 12, 20, 9, 0, 0),
                End = new DateTime(2026, 12, 20, 10, 0, 0)
            });

            var result = await service.GetByDateRangeAsync(
                new DateTime(2026, 12, 9, 0, 0, 0),
                new DateTime(2026, 12, 11, 23, 59, 59));

            result.Should().HaveCount(1);
            result[0].Start.Day.Should().Be(10);
        }
    }
}
