using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;

namespace PetFlow.Infrastructure.BackgroundServices
{
    public class AuditLogCleanupService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly IConfiguration _configuration;
        private readonly ILogger<AuditLogCleanupService> _logger;

        public AuditLogCleanupService(
            IServiceProvider serviceProvider, 
            IConfiguration configuration,
            ILogger<AuditLogCleanupService> logger)
        {
            _serviceProvider = serviceProvider;
            _configuration = configuration;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("AuditLogRetentionService iniciado.");

            // Executa uma vez no início (com pequeno delay para o app inicializar)
            await Task.Delay(TimeSpan.FromSeconds(30), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await CleanupLogsAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Erro durante execução da rotina de retenção de logs de auditoria e erros.");
                }

                try
                {
                    // Calcula o delay até a próxima madrugada às 03:00 (UTC-3 => 06:00 UTC)
                    var delay = GetDelayUntilNextRun(6); // 06:00 UTC = 03:00 BRT
                    _logger.LogInformation("Próxima purga de auditoria agendada para daqui a {Hours:F1} horas.", delay.TotalHours);
                    await Task.Delay(delay, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
            }

            _logger.LogInformation("AuditLogRetentionService finalizado.");
        }

        private async Task CleanupLogsAsync(CancellationToken ct)
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<IPetFlowDbContext>();

            // Configuração de retenção: padrão 30 dias (ADM-02)
            int retentionDays = _configuration.GetValue<int>("AuditLog:RetentionDays", 30);
            if (retentionDays < 1) retentionDays = 30;

            var cutoffDate = DateTime.UtcNow.AddDays(-retentionDays);
            _logger.LogInformation("Iniciando purga de logs de auditoria anteriores a {Date} ({Days} dias de retenção)", cutoffDate, retentionDays);

            try
            {
                // Purga em lote direta no MySQL sem trazer registros para a memória RAM (ADM-02)
                var deletedLogsCount = await context.AuditLogs
                    .IgnoreQueryFilters()
                    .Where(l => l.Timestamp < cutoffDate)
                    .ExecuteDeleteAsync(ct);

                _logger.LogInformation("Purga concluída com sucesso. {Count} registros de auditoria expurgados.", deletedLogsCount);

                // Expurgar também exceções antigas resolvidas (mais de 30 dias) ou não resolvidas (mais de 60 dias)
                var cutoffExceptionsResolved = DateTime.UtcNow.AddDays(-30);
                var cutoffExceptionsOld = DateTime.UtcNow.AddDays(-60);

                var deletedExceptionsCount = await context.SystemExceptionLogs
                    .IgnoreQueryFilters()
                    .Where(e => (e.IsResolved && e.Timestamp < cutoffExceptionsResolved) || e.Timestamp < cutoffExceptionsOld)
                    .ExecuteDeleteAsync(ct);

                if (deletedExceptionsCount > 0)
                {
                    _logger.LogInformation("{Count} registros antigos de exceções expurgados.", deletedExceptionsCount);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Falha ao executar purga com ExecuteDeleteAsync. Tentando fallback tradicional...");
                
                // Fallback de compatibilidade caso ExecuteDeleteAsync não seja suportado em algum provider
                var logsToRemove = await context.AuditLogs
                    .IgnoreQueryFilters()
                    .Where(l => l.Timestamp < cutoffDate)
                    .Take(1000)
                    .ToListAsync(ct);

                if (logsToRemove.Count > 0)
                {
                    context.AuditLogs.RemoveRange(logsToRemove);
                    await context.SaveChangesAsync(ct);
                    _logger.LogInformation("Fallback: {Count} registros removidos.", logsToRemove.Count);
                }
            }
        }

        private static TimeSpan GetDelayUntilNextRun(int targetUtcHour)
        {
            var now = DateTime.UtcNow;
            var target = new DateTime(now.Year, now.Month, now.Day, targetUtcHour, 0, 0, DateTimeKind.Utc);
            if (now >= target)
            {
                target = target.AddDays(1);
            }
            return target - now;
        }
    }
}
