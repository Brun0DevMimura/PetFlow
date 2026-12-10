using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Moq;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Domain.Enums;
using PetFlow.Infrastructure.Data;
using PetFlow.Infrastructure.Services;
using PetFlow.Shared.DTOs.Plans;
using Xunit;

namespace PetFlow.UnitTests.Services
{
    public class PlanPropagationTests
    {
        [Fact]
        public async Task PropagateAdjustment_AndBulkMigrate_ShouldUpdateActiveLinksAndPendingPayments()
        {
            var tenantId = Guid.NewGuid();
            var userMock = new Mock<ICurrentUserService>();
            userMock.Setup(u => u.TenantId).Returns(tenantId);

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase($"PlanProp_{Guid.NewGuid()}")
                .Options;

            await using var ctx = new PetFlowDbContext(options, userMock.Object);

            var p1 = new Patient { Id = Guid.NewGuid(), TenantId = tenantId, FullName = "Ana" };
            var planA = new Plan { Id = Guid.NewGuid(), TenantId = tenantId, Name = "Mensal 1x", Price = 200m, Type = PlanType.Monthly, Active = true };
            var planB = new Plan { Id = Guid.NewGuid(), TenantId = tenantId, Name = "Mensal 2x", Price = 360m, Type = PlanType.Monthly, Active = true };
            var link = new PatientPlan { Id = Guid.NewGuid(), TenantId = tenantId, PatientId = p1.Id, PlanId = planA.Id, Price = 200m, Active = true };
            var pendingPay = new Payment { Id = Guid.NewGuid(), TenantId = tenantId, PatientId = p1.Id, PatientPlanId = link.Id, Amount = 200m, DueDate = DateTime.Today, Status = PaymentStatus.Pending };

            ctx.Patients.Add(p1);
            ctx.Plans.AddRange(planA, planB);
            ctx.PatientPlans.Add(link);
            ctx.Payments.Add(pendingPay);
            await ctx.SaveChangesAsync();

            var service = new PlanService(ctx, userMock.Object);

            var affected = await service.PropagatePlanAdjustmentAsync(planA.Id, new PropagatePlanAdjustmentRequest
            {
                NewPrice = 230m,
                UpdatePendingPayments = true
            });

            affected.Should().Be(1);
            (await ctx.Plans.FirstAsync(p => p.Id == planA.Id)).Price.Should().Be(230m);
            (await ctx.PatientPlans.FirstAsync(l => l.Id == link.Id)).Price.Should().Be(230m);
            (await ctx.Payments.FirstAsync(p => p.Id == pendingPay.Id)).Amount.Should().Be(230m);

            var migrated = await service.BulkMigratePlanAsync(new BulkMigratePlanRequest
            {
                PatientPlanIds = new List<Guid> { link.Id },
                TargetPlanId = planB.Id,
                UpdatePriceToTargetPlan = true
            });

            migrated.Should().Be(1);
            var migratedLink = await ctx.PatientPlans.FirstAsync(l => l.Id == link.Id);
            migratedLink.PlanId.Should().Be(planB.Id);
            migratedLink.Price.Should().Be(360m);
        }
    }
}
