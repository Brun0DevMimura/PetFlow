using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;

namespace PetFlow.Infrastructure.Services
{
    public interface IBirthdayNotificationRunner
    {
        Task<int> ProcessBirthdaysForTenantAsync(Guid tenantId, DateTime referenceDate, CancellationToken ct = default);
    }

    /// <summary>
    /// INT-06: Fluxo automático diário de felicitações de aniversário via E-mail + Notificação In-App/Push (idempotente).
    /// </summary>
    public class BirthdayNotificationRunner : IBirthdayNotificationRunner
    {
        private readonly IPetFlowDbContext _context;
        private readonly IEmailService _emailService;
        private readonly ILogger<BirthdayNotificationRunner> _logger;

        public BirthdayNotificationRunner(
            IPetFlowDbContext context,
            IEmailService emailService,
            ILogger<BirthdayNotificationRunner> logger)
        {
            _context = context;
            _emailService = emailService;
            _logger = logger;
        }

        public async Task<int> ProcessBirthdaysForTenantAsync(Guid tenantId, DateTime referenceDate, CancellationToken ct = default)
        {
            var dayStart = referenceDate.Date;
            var dayEnd = dayStart.AddDays(1);

            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId && t.Active, ct);
            if (tenant == null) return 0;

            var birthdayPatients = await _context.Patients
                .IgnoreQueryFilters()
                .Where(p => p.TenantId == tenantId
                            && p.Active
                            && !p.IsDeleted
                            && p.BirthDate.HasValue
                            && p.BirthDate.Value.Month == referenceDate.Month
                            && p.BirthDate.Value.Day == referenceDate.Day)
                .ToListAsync(ct);

            if (birthdayPatients.Count == 0) return 0;

            var alreadyNotifiedIds = await _context.AppNotifications
                .IgnoreQueryFilters()
                .Where(n => n.TenantId == tenantId
                            && n.Category == "Birthday"
                            && n.CreatedAt >= dayStart
                            && n.CreatedAt < dayEnd
                            && n.PatientId.HasValue)
                .Select(n => n.PatientId!.Value)
                .Distinct()
                .ToListAsync(ct);

            var notifiedSet = alreadyNotifiedIds.ToHashSet();
            int createdCount = 0;

            var notificationTime = referenceDate.Date == DateTime.UtcNow.Date
                ? DateTime.UtcNow
                : referenceDate.Date.Add(DateTime.UtcNow.TimeOfDay);

            foreach (var patient in birthdayPatients)
            {
                if (notifiedSet.Contains(patient.Id)) continue;

                // 1. Notificação In-App para a equipe da clínica
                _context.AppNotifications.Add(new AppNotification
                {
                    Id = Guid.NewGuid(),
                    TenantId = tenantId,
                    PatientId = patient.Id,
                    Channel = "InApp",
                    Category = "Birthday",
                    Title = $"🎂 Aniversariante do dia: {patient.FullName}",
                    Message = $"Hoje é aniversário de {patient.FullName}! Abra o perfil para parabenizar ou enviar uma mensagem.",
                    ActionUrl = $"/patients/{patient.Id}",
                    Status = "Delivered",
                    CreatedAt = notificationTime
                });
                createdCount++;

                // P3 / TH2-22: E-mails operacionais removidos — felicitações permanecem apenas como notificação In-App acionável com WhatsApp manual.
            }

            if (createdCount > 0)
            {
                await _context.SaveChangesAsync(ct);
            }

            return createdCount;
        }
    }

    public class BirthdayNotificationBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<BirthdayNotificationBackgroundService> _logger;

        public BirthdayNotificationBackgroundService(IServiceScopeFactory scopeFactory, ILogger<BirthdayNotificationBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await Task.Delay(TimeSpan.FromMinutes(1), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<PetFlowDbContext>();
                    var runner = scope.ServiceProvider.GetRequiredService<IBirthdayNotificationRunner>();

                    var activeTenantIds = await db.Tenants
                        .Where(t => t.Active && !t.IsInQuarantine)
                        .Select(t => t.Id)
                        .ToListAsync(stoppingToken);

                    foreach (var tid in activeTenantIds)
                    {
                        await runner.ProcessBirthdaysForTenantAsync(tid, DateTime.Today, stoppingToken);
                    }
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogError(ex, "Erro no BirthdayNotificationBackgroundService.");
                }

                await Task.Delay(TimeSpan.FromHours(6), stoppingToken);
            }
        }
    }
}
