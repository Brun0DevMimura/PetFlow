using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Domain.Enums;
using PetFlow.Infrastructure.Data;
using PetFlow.Infrastructure.Services;
using PetFlow.Shared.DTOs.Payments;
using Xunit;

namespace PetFlow.UnitTests.Services
{
    public class PaymentServiceTests
    {
        private static (PetFlowDbContext context, PaymentService service, Guid tenantId, Patient patient) CreateSut()
        {
            var tenantId = Guid.NewGuid();
            var currentUserMock = new Mock<ICurrentUserService>();
            currentUserMock.Setup(u => u.TenantId).Returns(tenantId);
            currentUserMock.Setup(u => u.UserId).Returns("admin-1");

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase($"PaymentTests_{Guid.NewGuid()}")
                .Options;

            var context = new PetFlowDbContext(options, currentUserMock.Object);
            var patient = new Patient { Id = Guid.NewGuid(), TenantId = tenantId, FullName = "Carlos Souza", Phone = "11988887777" };
            context.Patients.Add(patient);
            context.SaveChanges();

            var service = new PaymentService(context, currentUserMock.Object);
            return (context, service, tenantId, patient);
        }

        [Fact]
        public async Task CreateAndMarkAsPaidAsync_ShouldUpdateStatusMethodAndAmount()
        {
            var (context, service, tenantId, patient) = CreateSut();

            var paymentId = await service.CreatePaymentAsync(new CreatePaymentDto
            {
                PatientId = patient.Id,
                Amount = 350.00m,
                DueDate = DateTime.Today,
                Status = "Pending",
                Notes = "Mensalidade Pilates"
            });

            await service.MarkAsPaidAsync(paymentId, "PIX", 340.00m);

            var persisted = await context.Payments.FirstAsync(p => p.Id == paymentId);
            persisted.TenantId.Should().Be(tenantId);
            persisted.Status.Should().Be(PaymentStatus.Paid);
            persisted.PaymentMethod.Should().Be("PIX");
            persisted.Amount.Should().Be(340.00m);
            persisted.PaidAt.Should().NotBeNull();
        }

        [Fact]
        public async Task DeletePaymentAsync_ShouldRemovePayment()
        {
            var (context, service, _, patient) = CreateSut();

            var paymentId = await service.CreatePaymentAsync(new CreatePaymentDto
            {
                PatientId = patient.Id,
                Amount = 200.00m,
                DueDate = DateTime.Today,
                Status = "Pending"
            });

            await service.DeletePaymentAsync(paymentId);

            var exists = await context.Payments.AnyAsync(p => p.Id == paymentId);
            exists.Should().BeFalse();
        }

        [Fact]
        public async Task GenerateMonthlyPaymentsAsync_ShouldBeIdempotent_AndClampDay31Safely()
        {
            var (context, service, tenantId, patient) = CreateSut();

            var plan = new Plan
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                Name = "Mensal 2x",
                Type = PlanType.Monthly,
                Price = 420.00m,
                Active = true
            };
            var patientPlan = new PatientPlan
            {
                Id = Guid.NewGuid(),
                TenantId = tenantId,
                PatientId = patient.Id,
                PlanId = plan.Id,
                Price = 420.00m,
                PaymentDay = 31, // Edge case: meses com 28/30 dias
                Active = true
            };

            context.Plans.Add(plan);
            context.PatientPlans.Add(patientPlan);
            await context.SaveChangesAsync();

            await service.GenerateMonthlyPaymentsAsync();
            await service.GenerateMonthlyPaymentsAsync(); // Segunda chamada não pode duplicar

            var payments = await context.Payments.Where(p => p.PatientPlanId == patientPlan.Id).ToListAsync();
            payments.Should().HaveCount(1);
            payments[0].Amount.Should().Be(420.00m);
            payments[0].DueDate.Month.Should().Be(DateTime.Today.Month);
        }
    }
}
