using System;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading.Tasks;
using PetFlow.Shared.DTOs.Dashboard;

namespace PetFlow.Blazor.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly HttpClient _http;

        public DashboardService(HttpClient http)
        {
            _http = http;
        }

        public async Task<DashboardSummaryDto> GetSummaryAsync(string? professionalId = null)
        {
            var url = string.IsNullOrWhiteSpace(professionalId)
                ? "api/dashboard/summary"
                : $"api/dashboard/summary?professionalId={Uri.EscapeDataString(professionalId)}";
            var response = await _http.GetFromJsonAsync<DashboardSummaryDto>(url);
            return response ?? new DashboardSummaryDto();
        }

        public async Task<DashboardChartsDto> GetChartsAsync(string? professionalId = null)
        {
            var url = string.IsNullOrWhiteSpace(professionalId)
                ? "api/dashboard/charts"
                : $"api/dashboard/charts?professionalId={Uri.EscapeDataString(professionalId)}";
            var response = await _http.GetFromJsonAsync<DashboardChartsDto>(url);
            return response ?? new DashboardChartsDto();
        }
    }
}
