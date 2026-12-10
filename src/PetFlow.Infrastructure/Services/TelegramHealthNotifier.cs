using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using PetFlow.Infrastructure.Data;

namespace PetFlow.Infrastructure.Services
{
    public interface ITelegramAlertService
    {
        Task<(bool Sent, string Details)> SendAlertAsync(string message, CancellationToken ct = default);
    }

    /// <summary>
    /// DEP-03: Serviço de envio de alertas de disponibilidade/saúde via Telegram Bot API.
    /// </summary>
    public class TelegramAlertService : ITelegramAlertService
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly IConfiguration _configuration;
        private readonly ILogger<TelegramAlertService> _logger;

        public TelegramAlertService(
            IHttpClientFactory httpClientFactory,
            IConfiguration configuration,
            ILogger<TelegramAlertService> logger)
        {
            _httpClientFactory = httpClientFactory;
            _configuration = configuration;
            _logger = logger;
        }

        public async Task<(bool Sent, string Details)> SendAlertAsync(string message, CancellationToken ct = default)
        {
            var botToken = _configuration["Observability:TelegramBotToken"]
                ?? Environment.GetEnvironmentVariable("TELEGRAM_BOT_TOKEN");
            var chatId = _configuration["Observability:TelegramChatId"]
                ?? Environment.GetEnvironmentVariable("TELEGRAM_CHAT_ID");

            if (string.IsNullOrWhiteSpace(botToken) || string.IsNullOrWhiteSpace(chatId)
                || botToken.StartsWith("DEFINIDO_VIA_ENV_VAR"))
            {
                return (false, "Telegram não configurado (defina TELEGRAM_BOT_TOKEN e TELEGRAM_CHAT_ID).");
            }

            try
            {
                var client = _httpClientFactory.CreateClient();
                client.Timeout = TimeSpan.FromSeconds(8);
                var url = $"https://api.telegram.org/bot{botToken}/sendMessage";
                var payload = new
                {
                    chat_id = chatId,
                    text = message,
                    parse_mode = "HTML"
                };

                using var resp = await client.PostAsJsonAsync(url, payload, ct);
                if (resp.IsSuccessStatusCode)
                    return (true, "Alerta enviado com sucesso ao Telegram.");

                var err = await resp.Content.ReadAsStringAsync(ct);
                _logger.LogWarning("Falha ao enviar alerta Telegram ({Status}): {Body}", resp.StatusCode, err);
                return (false, $"Telegram retornou {(int)resp.StatusCode}.");
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro de rede ao notificar Telegram.");
                return (false, ex.Message);
            }
        }
    }

    /// <summary>
    /// DEP-03: Monitor periódico de saúde do banco de dados com alerta instantâneo de queda/recuperação no Telegram.
    /// </summary>
    public class HealthMonitorBackgroundService : BackgroundService
    {
        private readonly IServiceScopeFactory _scopeFactory;
        private readonly ILogger<HealthMonitorBackgroundService> _logger;
        private bool _wasUnhealthy = false;

        public HealthMonitorBackgroundService(IServiceScopeFactory scopeFactory, ILogger<HealthMonitorBackgroundService> logger)
        {
            _scopeFactory = scopeFactory;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Aguarda inicialização da API antes da primeira checagem
            await Task.Delay(TimeSpan.FromSeconds(45), stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _scopeFactory.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<PetFlowDbContext>();
                    var telegram = scope.ServiceProvider.GetRequiredService<ITelegramAlertService>();

                    var canConnect = await db.Database.CanConnectAsync(stoppingToken);
                    if (!canConnect && !_wasUnhealthy)
                    {
                        _wasUnhealthy = true;
                        await telegram.SendAlertAsync(
                            $"🚨 <b>PetFlow ALERTA</b>\n" +
                            $"O banco de dados não respondeu ao healthcheck em {DateTime.UtcNow:dd/MM/yyyy HH:mm:ss} UTC.",
                            stoppingToken);
                    }
                    else if (canConnect && _wasUnhealthy)
                    {
                        _wasUnhealthy = false;
                        await telegram.SendAlertAsync(
                            $"✅ <b>PetFlow RECUPERADO</b>\n" +
                            $"Conexão com o banco restabelecida em {DateTime.UtcNow:dd/MM/yyyy HH:mm:ss} UTC.",
                            stoppingToken);
                    }
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    _logger.LogWarning(ex, "Erro no HealthMonitorBackgroundService.");
                }

                await Task.Delay(TimeSpan.FromMinutes(5), stoppingToken);
            }
        }
    }
}
