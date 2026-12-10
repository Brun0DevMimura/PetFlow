using System.Net.Http.Json;
using PetFlow.Shared.DTOs.Plans;

namespace PetFlow.Blazor.Services
{
    public interface IPlanService
    {
        Task<List<PlanDto>> GetAllAsync(bool includeInactive = false);
        Task<PlanDto?> GetByIdAsync(Guid id);
        Task<Guid> CreateAsync(CreatePlanDto dto);
        Task UpdateAsync(UpdatePlanDto dto);
        Task ToggleStatusAsync(Guid id);
        Task DeleteAsync(Guid id);
        Task<List<PatientPlanDto>> GetPatientPlansAsync(Guid patientId);
        Task<Guid> AddPatientPlanAsync(CreatePatientPlanDto dto);
        Task RemovePatientPlanAsync(Guid patientPlanId);
        Task TogglePatientPlanStatusAsync(Guid patientPlanId);
        Task UpdatePatientPlanAsync(UpdatePatientPlanDto dto);
        Task<Guid> RenewPatientPlanAsync(RenewPatientPlanDto dto);
        Task<RetroactiveSessionsCheckResultDto> CheckRetroactiveSessionsAsync(Guid patientId, DateTime startDate, DateTime? endDate);
        Task<List<PlanStudentLinkDto>> GetPlanStudentsAsync(Guid planId);
        Task<string> PropagateAdjustmentAsync(Guid planId, PropagatePlanAdjustmentRequest request);
        Task<string> BulkMigrateAsync(BulkMigratePlanRequest request);
    }

    public class PlanService : IPlanService
    {
        private readonly HttpClient _httpClient;

        public PlanService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<PlanDto>> GetAllAsync(bool includeInactive = false)
        {
            var url = includeInactive ? "api/plans?includeInactive=true" : "api/plans";
            var response = await _httpClient.GetFromJsonAsync<List<PlanDto>>(url);
            return response ?? new List<PlanDto>();
        }

        public async Task<PlanDto?> GetByIdAsync(Guid id)
        {
            return await _httpClient.GetFromJsonAsync<PlanDto>($"api/plans/{id}");
        }

        public async Task<Guid> CreateAsync(CreatePlanDto dto)
        {
            var response = await _httpClient.PostAsJsonAsync("api/plans", dto);
            if (!response.IsSuccessStatusCode)
            {
                var error = CleanErrorMessage(await response.Content.ReadAsStringAsync());
                throw new Exception(string.IsNullOrWhiteSpace(error) ? $"Erro ({response.StatusCode}) ao criar plano." : error);
            }
            return await response.Content.ReadFromJsonAsync<Guid>();
        }

        public async Task UpdateAsync(UpdatePlanDto dto)
        {
            var response = await _httpClient.PutAsJsonAsync($"api/plans/{dto.Id}", dto);
            if (!response.IsSuccessStatusCode)
            {
                var error = CleanErrorMessage(await response.Content.ReadAsStringAsync());
                throw new Exception(string.IsNullOrWhiteSpace(error) ? $"Erro ({response.StatusCode}) ao atualizar plano." : error);
            }
        }

        public async Task ToggleStatusAsync(Guid id)
        {
            var response = await _httpClient.PatchAsync($"api/plans/{id}/toggle", null);
            if (!response.IsSuccessStatusCode)
            {
                var error = CleanErrorMessage(await response.Content.ReadAsStringAsync());
                throw new Exception(string.IsNullOrWhiteSpace(error) ? $"Erro ({response.StatusCode}) ao alterar status do plano." : error);
            }
        }

        public async Task DeleteAsync(Guid id)
        {
            var response = await _httpClient.DeleteAsync($"api/plans/{id}");
            if (!response.IsSuccessStatusCode)
            {
                var error = CleanErrorMessage(await response.Content.ReadAsStringAsync());
                throw new Exception(string.IsNullOrWhiteSpace(error) ? $"Erro ({response.StatusCode}) ao excluir plano." : error);
            }
        }

        public async Task<List<PatientPlanDto>> GetPatientPlansAsync(Guid patientId)
        {
            var response = await _httpClient.GetFromJsonAsync<List<PatientPlanDto>>($"api/plans/patient/{patientId}");
            return response ?? new List<PatientPlanDto>();
        }

        public async Task<Guid> AddPatientPlanAsync(CreatePatientPlanDto dto)
        {
            var response = await _httpClient.PostAsJsonAsync("api/plans/patient", dto);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<Guid>();
        }

        public async Task RemovePatientPlanAsync(Guid patientPlanId)
        {
            var response = await _httpClient.DeleteAsync($"api/plans/patient/{patientPlanId}");
            response.EnsureSuccessStatusCode();
        }

        public async Task TogglePatientPlanStatusAsync(Guid patientPlanId)
        {
            var response = await _httpClient.PatchAsync($"api/plans/patient/{patientPlanId}/toggle", null);
            response.EnsureSuccessStatusCode();
        }

        public async Task UpdatePatientPlanAsync(UpdatePatientPlanDto dto)
        {
            var response = await _httpClient.PutAsJsonAsync($"api/plans/patient/{dto.Id}", dto);
            response.EnsureSuccessStatusCode();
        }

        public async Task<Guid> RenewPatientPlanAsync(RenewPatientPlanDto dto)
        {
            var response = await _httpClient.PostAsJsonAsync("api/plans/patient/renew", dto);
            if (!response.IsSuccessStatusCode) throw new Exception(CleanErrorMessage(await response.Content.ReadAsStringAsync()));
            return await response.Content.ReadFromJsonAsync<Guid>();
        }

        public async Task<RetroactiveSessionsCheckResultDto> CheckRetroactiveSessionsAsync(Guid patientId, DateTime startDate, DateTime? endDate)
        {
            var url = $"api/plans/patient/{patientId}/retroactive-sessions?startDate={startDate:yyyy-MM-dd}";
            if (endDate.HasValue)
            {
                url += $"&endDate={endDate.Value:yyyy-MM-dd}";
            }
            return await _httpClient.GetFromJsonAsync<RetroactiveSessionsCheckResultDto>(url) ?? new();
        }

        public async Task<List<PlanStudentLinkDto>> GetPlanStudentsAsync(Guid planId)
        {
            return await _httpClient.GetFromJsonAsync<List<PlanStudentLinkDto>>($"api/plans/{planId}/students") ?? new();
        }

        public async Task<string> PropagateAdjustmentAsync(Guid planId, PropagatePlanAdjustmentRequest request)
        {
            var response = await _httpClient.PostAsJsonAsync($"api/plans/{planId}/propagate-adjustment", request);
            if (!response.IsSuccessStatusCode) throw new Exception(CleanErrorMessage(await response.Content.ReadAsStringAsync()));
            return "Reajuste propagado com sucesso!";
        }

        public async Task<string> BulkMigrateAsync(BulkMigratePlanRequest request)
        {
            var response = await _httpClient.PostAsJsonAsync("api/plans/bulk-migrate", request);
            if (!response.IsSuccessStatusCode) throw new Exception(CleanErrorMessage(await response.Content.ReadAsStringAsync()));
            return "Alunos migrados com sucesso!";
        }

        private static string CleanErrorMessage(string? rawError)
        {
            if (string.IsNullOrWhiteSpace(rawError)) return string.Empty;
            return rawError.Trim().Trim('"');
        }
    }
}
