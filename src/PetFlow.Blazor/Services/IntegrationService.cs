using System.Net.Http.Json;
using PetFlow.Shared.DTOs.Integrations;

namespace PetFlow.Blazor.Services
{
    public class IntegrationService
    {
        private readonly HttpClient _httpClient;

        public IntegrationService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public string GetApiBaseUrl() => _httpClient.BaseAddress?.ToString() ?? "";

        public async Task<string> GetGoogleAuthUrlAsync(string redirectUri)
        {
            var response = await _httpClient.GetFromJsonAsync<AuthUrlResponse>($"api/integrations/google/auth-url?redirectUri={Uri.EscapeDataString(redirectUri)}");
            return response?.Url ?? string.Empty;
        }

        public async Task<IntegrationStatusDto> ConnectGoogleAsync(string code, string redirectUri)
        {
            var dto = new ConnectGoogleCalendarDto { Code = code, RedirectUri = redirectUri };
            var response = await _httpClient.PostAsJsonAsync("api/integrations/google/callback", dto);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<IntegrationStatusDto>() ?? new IntegrationStatusDto();
        }

        public async Task<IntegrationStatusDto> GetStatusAsync()
        {
            return await _httpClient.GetFromJsonAsync<IntegrationStatusDto>("api/integrations/status") ?? new IntegrationStatusDto();
        }

        public async Task DisconnectGoogleAsync()
        {
            var response = await _httpClient.PostAsync("api/integrations/google/disconnect", null);
            response.EnsureSuccessStatusCode();
        }

        public async Task<List<GoogleCalendarListEntryDto>> GetCalendarsAsync()
        {
            return await _httpClient.GetFromJsonAsync<List<GoogleCalendarListEntryDto>>("api/integrations/google/calendars") ?? new List<GoogleCalendarListEntryDto>();
        }

        public async Task UpdateCalendarSettingsAsync(UpdateCalendarSettingsDto dto)
        {
            var response = await _httpClient.PostAsJsonAsync("api/integrations/google/calendars/settings", dto);
            response.EnsureSuccessStatusCode();
        }

        private class AuthUrlResponse { public string Url { get; set; } = ""; }
    }
}
