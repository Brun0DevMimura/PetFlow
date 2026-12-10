using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;
using PetFlow.Shared.DTOs.Notifications;

namespace PetFlow.Blazor.Services
{
    public interface IAppNotificationsClientService
    {
        Task<List<AppNotificationDto>> GetMyNotificationsAsync(int take = 30);
        Task MarkAsReadAsync(Guid id);
        Task MarkAllAsReadAsync();
        Task<NotificationMetricsDashboardDto?> GetMetricsAsync(int days = 30);
        Task<string> RunBirthdaysNowAsync();
        Task ReportClientErrorAsync(string message, string? stackTrace = null, string? route = null);
    }

    public class AppNotificationsClientService : IAppNotificationsClientService
    {
        private readonly HttpClient _http;

        public AppNotificationsClientService(HttpClient http)
        {
            _http = http;
        }

        public async Task<List<AppNotificationDto>> GetMyNotificationsAsync(int take = 30)
        {
            return await _http.GetFromJsonAsync<List<AppNotificationDto>>($"api/app-notifications?take={take}") ?? new();
        }

        public async Task MarkAsReadAsync(Guid id)
        {
            await _http.PostAsync($"api/app-notifications/{id}/read", null);
        }

        public async Task MarkAllAsReadAsync()
        {
            await _http.PostAsync("api/app-notifications/read-all", null);
        }

        public async Task<NotificationMetricsDashboardDto?> GetMetricsAsync(int days = 30)
        {
            return await _http.GetFromJsonAsync<NotificationMetricsDashboardDto>($"api/app-notifications/metrics?days={days}");
        }

        public async Task<string> RunBirthdaysNowAsync()
        {
            var resp = await _http.PostAsync("api/app-notifications/run-birthdays", null);
            if (!resp.IsSuccessStatusCode) return "Não foi possível executar a verificação de aniversariantes.";
            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
            return doc.RootElement.TryGetProperty("message", out var m) ? m.GetString() ?? "Concluído." : "Concluído.";
        }

        public async Task ReportClientErrorAsync(string message, string? stackTrace = null, string? route = null)
        {
            try
            {
                await _http.PostAsJsonAsync("api/app-notifications/client-error", new ClientErrorReportDto
                {
                    Message = message,
                    StackTrace = stackTrace,
                    Route = route
                });
            }
            catch { }
        }
    }

    /// <summary>
    /// INT-08: Serviço de cache client-side sobre IndexedDB com TTL.
    /// </summary>
    public class ClientCacheService
    {
        private readonly IJSRuntime _js;

        public ClientCacheService(IJSRuntime js)
        {
            _js = js;
        }

        public async Task SetAsync<T>(string key, T value, int ttlSeconds = 300)
        {
            try
            {
                var json = JsonSerializer.Serialize(value);
                await _js.InvokeAsync<bool>("localCacheDb.setItem", key, json, ttlSeconds);
            }
            catch { }
        }

        public async Task<T?> GetAsync<T>(string key)
        {
            try
            {
                var json = await _js.InvokeAsync<string?>("localCacheDb.getItem", key);
                if (string.IsNullOrWhiteSpace(json)) return default;
                return JsonSerializer.Deserialize<T>(json);
            }
            catch
            {
                return default;
            }
        }

        public async Task RemoveAsync(string key)
        {
            try { await _js.InvokeAsync<bool>("localCacheDb.removeItem", key); } catch { }
        }

        public async Task ClearAllAsync()
        {
            try { await _js.InvokeAsync<bool>("localCacheDb.clearAll"); } catch { }
        }
    }
}
