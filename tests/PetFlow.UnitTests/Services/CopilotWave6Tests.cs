using System.Text.Json;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;
using PetFlow.Infrastructure.Services;
using PetFlow.Shared.DTOs.Appointments;
using PetFlow.Shared.DTOs.Copilot;
using PetFlow.Shared.DTOs.Evolutions;
using PetFlow.Shared.Utils;
using Xunit;

namespace PetFlow.UnitTests.Services
{
    public class CopilotWave6Tests
    {
        [Fact]
        public void AiGovernanceHelper_ShouldRedactPii_ResolveQuotas_AndEstimateCost()
        {
            var raw = "Paciente João Silva, CPF 123.456.789-00, RG 12.345.678-9, email joao@clinica.com apresentou melhora lombar.";
            var redacted = AiGovernanceHelper.RedactSensitivePii(raw);

            redacted.Should().NotContain("123.456.789-00");
            redacted.Should().NotContain("12.345.678-9");
            redacted.Should().NotContain("joao@clinica.com");
            redacted.Should().Contain("melhora lombar");

            AiGovernanceHelper.GetFirstNameOnly("Maria Clara Souza").Should().Be("Maria");
            AiGovernanceHelper.GetDefaultMonthlyCreditsForPlan("Trial").Should().Be(30);
            AiGovernanceHelper.GetDefaultMonthlyCreditsForPlan("Starter").Should().Be(20);
            AiGovernanceHelper.GetDefaultMonthlyCreditsForPlan("Pro").Should().Be(300);
            AiGovernanceHelper.GetDefaultMonthlyCreditsForPlan("Enterprise").Should().Be(1500);
            AiGovernanceHelper.ResolveEffectiveMonthlyLimit("Starter", 500).Should().Be(500);

            var cost = AiGovernanceHelper.EstimateCostUsd(10_000, 2_000, "gemini-2.5-flash");
            cost.Should().BeGreaterThan(0m).And.BeLessThan(0.01m);
        }

        [Fact]
        public async Task CopilotService_ShouldBlockWhenQuotaExceeded_OrAiDisabled()
        {
            var tenantId = Guid.NewGuid();
            var currentUser = new Mock<ICurrentUserService>();
            currentUser.Setup(u => u.TenantId).Returns(tenantId);
            currentUser.Setup(u => u.UserId).Returns("user-1");

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase($"CopilotQuota_{Guid.NewGuid()}")
                .Options;

            using var context = new PetFlowDbContext(options, currentUser.Object);
            context.Tenants.Add(new Tenant
            {
                Id = tenantId,
                Name = "Studio Quota",
                SubscriptionPlan = "Starter",
                MonthlyAiCreditsLimit = 1,
                IsAiEnabled = true
            });
            context.AiUsageLogs.Add(new AiUsageLog
            {
                TenantId = tenantId,
                UserId = "user-1",
                FeatureType = "ChatText",
                Success = true,
                CreatedAt = DateTime.UtcNow
            });
            await context.SaveChangesAsync();

            var sut = CreateCopilotSut(context, currentUser.Object);

            // 1. Cota excedida (1/1)
            var exceeded = await sut.ChatAsync(new CopilotChatRequestDto { Message = "Agenda de hoje" });
            exceeded.QuotaExceeded.Should().BeTrue();
            exceeded.RemainingMonthlyQuota.Should().Be(0);

            // 2. Admin desativa IA e aumenta limite
            var updatedQuota = await sut.UpdateTenantAiLimitAsync(tenantId, new UpdateTenantAiLimitDto
            {
                IsAiEnabled = false,
                MonthlyAiCreditsLimit = 100
            });
            updatedQuota!.IsAiEnabled.Should().BeFalse();
            updatedQuota.MonthlyLimit.Should().Be(100);

            var disabled = await sut.ChatAsync(new CopilotChatRequestDto { Message = "Agenda de hoje" });
            disabled.IsAiDisabled.Should().BeTrue();
        }

        [Fact]
        public async Task CopilotService_ShouldBlockCodeRequests_AndAllowDirectAutomationChips_WithZeroTokens()
        {
            var tenantId = Guid.NewGuid();
            var currentUser = new Mock<ICurrentUserService>();
            currentUser.Setup(u => u.TenantId).Returns(tenantId);
            currentUser.Setup(u => u.UserId).Returns("user-code");

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase($"CopilotGuard_{Guid.NewGuid()}")
                .Options;

            using var context = new PetFlowDbContext(options, currentUser.Object);
            context.Tenants.Add(new Tenant
            {
                Id = tenantId,
                Name = "Studio Guard",
                SubscriptionPlan = "Starter",
                MonthlyAiCreditsLimit = 1,
                IsAiEnabled = true
            });
            await context.SaveChangesAsync();

            var sut = CreateCopilotSut(context, currentUser.Object);

            // 1. Bloqueio de geração de código (0 tokens)
            var codeResp = await sut.ChatAsync(new CopilotChatRequestDto { Message = "Escreva um código em Python para mim" });
            codeResp.IsAutomation.Should().BeTrue();
            codeResp.ReplyText.Should().Contain("Não realizo geração");

            // 2. Chip explícito de Automação Direta (0 créditos consumidos)
            var autoResp = await sut.ChatAsync(new CopilotChatRequestDto { QuickAutomationKey = "today_schedule", Message = "Agenda de hoje" });
            autoResp.IsAutomation.Should().BeTrue();
            autoResp.ExecutionOrigin.Should().Be("Automacao");
            autoResp.UsedMonthlyQuota.Should().Be(0);
        }

        [Fact]
        public async Task ExecuteActionAsync_ConfirmPayment_ShouldCallPaymentService()
        {
            var tenantId = Guid.NewGuid();
            var currentUser = new Mock<ICurrentUserService>();
            currentUser.Setup(u => u.TenantId).Returns(tenantId);
            currentUser.Setup(u => u.UserId).Returns("user-1");

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase($"CopilotExec_{Guid.NewGuid()}")
                .Options;
            using var context = new PetFlowDbContext(options, currentUser.Object);

            var paymentMock = new Mock<IPaymentService>();
            var paymentId = Guid.NewGuid();

            var sut = CreateCopilotSut(context, currentUser.Object, paymentMock: paymentMock);

            var res = await sut.ExecuteActionAsync(new ExecuteCopilotActionRequestDto
            {
                ActionType = "ConfirmPayment",
                PayloadJson = JsonSerializer.Serialize(new { PaymentId = paymentId, PaymentMethod = "Pix", Amount = 250.00m })
            });

            res.Success.Should().BeTrue();
            paymentMock.Verify(p => p.MarkAsPaidAsync(paymentId, "Pix", 250.00m), Times.Once);
        }

        private static MeufisioCopilotService CreateCopilotSut(
            PetFlowDbContext context,
            ICurrentUserService currentUser,
            Mock<IPaymentService>? paymentMock = null)
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
            return new MeufisioCopilotService(
                context,
                currentUser,
                new Mock<IAppointmentService>().Object,
                new Mock<IPatientService>().Object,
                new Mock<IEvolutionService>().Object,
                (paymentMock ?? new Mock<IPaymentService>()).Object,
                new Mock<IAuditLogService>().Object,
                config,
                new Mock<ILogger<MeufisioCopilotService>>().Object);
        }
    }
}
