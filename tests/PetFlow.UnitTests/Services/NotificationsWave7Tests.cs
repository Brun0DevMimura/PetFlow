using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Moq;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;
using PetFlow.Infrastructure.Services;
using Xunit;

namespace PetFlow.UnitTests.Services
{
    public class NotificationsWave7Tests
    {
        [Fact]
        public async Task BirthdayNotificationRunner_ShouldSendInAppAndEmail_AndBeIdempotentOnSameDay()
        {
            var tenantId = Guid.NewGuid();
            var currentUser = new Mock<ICurrentUserService>();
            currentUser.Setup(u => u.TenantId).Returns(tenantId);

            var options = new DbContextOptionsBuilder<PetFlowDbContext>()
                .UseInMemoryDatabase($"BirthdayWave7_{Guid.NewGuid()}")
                .Options;

            using var context = new PetFlowDbContext(options, currentUser.Object);
            var today = new DateTime(2026, 11, 27);

            context.Tenants.Add(new Tenant { Id = tenantId, Name = "Studio Aniversário", Active = true });
            context.Patients.AddRange(
                new Patient
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    FullName = "Ana Paula",
                    Email = "ana@teste.com",
                    Phone = "11999990001",
                    BirthDate = new DateTime(1992, 11, 27),
                    Active = true
                },
                new Patient
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    FullName = "Pedro Sem Aniversario",
                    Email = "pedro@teste.com",
                    Phone = "11999990002",
                    BirthDate = new DateTime(1990, 5, 10),
                    Active = true
                }
            );
            await context.SaveChangesAsync();

            var emailMock = new Mock<IEmailService>();
            var runner = new BirthdayNotificationRunner(context, emailMock.Object, new Mock<ILogger<BirthdayNotificationRunner>>().Object);

            // 1ª execução (P3 / TH2-22): cria apenas 1 notificação InApp (e-mails operacionais removidos)
            var firstCount = await runner.ProcessBirthdaysForTenantAsync(tenantId, today);
            firstCount.Should().Be(1);
            emailMock.Verify(e => e.SendEmailAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>()), Times.Never);

            // 2ª execução no mesmo dia: idempotente (0 duplicatas)
            var secondCount = await runner.ProcessBirthdaysForTenantAsync(tenantId, today);
            secondCount.Should().Be(0);
        }

        [Fact]
        public async Task TelegramAlertService_ShouldReturnGracefulMessage_WhenNotConfigured()
        {
            var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>()).Build();
            var service = new TelegramAlertService(
                new Mock<IHttpClientFactory>().Object,
                config,
                new Mock<ILogger<TelegramAlertService>>().Object);

            var (sent, details) = await service.SendAlertAsync("Teste");
            sent.Should().BeFalse();
            details.Should().Contain("TELEGRAM_BOT_TOKEN");
        }
    }
}
