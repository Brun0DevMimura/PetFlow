using System.Net.Http.Json;
using PetFlow.Shared.DTOs.Operations;

namespace PetFlow.Blazor.Services
{
    public interface IOperationsService
    {
        // CAD-05: Clínicas Parceiras
        Task<List<PartnerClinicDto>> GetPartnerClinicsAsync();
        Task<PartnerClinicDto?> CreatePartnerClinicAsync(SavePartnerClinicDto dto);
        Task<PartnerClinicDto?> UpdatePartnerClinicAsync(Guid id, SavePartnerClinicDto dto);
        Task<bool> DeletePartnerClinicAsync(Guid id);

        // CAD-06: Tipos de Serviço
        Task<List<ServiceTypeDto>> GetServiceTypesAsync();
        Task<List<ServiceTypeDto>> SeedDefaultServiceTypesAsync();
        Task<ServiceTypeDto?> CreateServiceTypeAsync(SaveServiceTypeDto dto);
        Task<ServiceTypeDto?> UpdateServiceTypeAsync(Guid id, SaveServiceTypeDto dto);
        Task<bool> DeleteServiceTypeAsync(Guid id);

        // FIN-08 & APT-07: Profissionais & Comissões
        Task<List<ProfessionalCommissionConfigDto>> GetProfessionalsConfigAsync();
        Task<ProfessionalCommissionConfigDto?> UpdateProfessionalCommissionAsync(string userId, UpdateProfessionalCommissionDto dto);

        // FIN-09: Relatório de Atendimentos & Comissões
        Task<ProfessionalCommissionReportDto?> GetCommissionReportAsync(DateTime start, DateTime end, string? professionalId = null);
        Task<byte[]?> DownloadCommissionReportCsvAsync(DateTime start, DateTime end, string? professionalId = null);

        // SPRINT P1: Fechamento Clínico-Financeiro (Extratos + Evoluções)
        Task<ClinicalClosingReportDto?> GetClinicalClosingReportAsync(DateTime start, DateTime end, string? professionalId = null, Guid? partnerClinicId = null);

        // APT-08: Home Care Pro
        Task<HomeCareSettingsDto?> GetHomeCareSettingsAsync();
        Task<HomeCareSettingsDto?> UpdateHomeCareSettingsAsync(HomeCareSettingsDto dto);
        Task<HomeCareDistanceResponseDto?> EstimateHomeCareDistanceAsync(HomeCareDistanceRequestDto request);
    }

    public class OperationsService : IOperationsService
    {
        private readonly HttpClient _http;

        public OperationsService(HttpClient http)
        {
            _http = http;
        }

        public async Task<List<PartnerClinicDto>> GetPartnerClinicsAsync()
        {
            return await _http.GetFromJsonAsync<List<PartnerClinicDto>>("api/operations/partner-clinics") ?? new();
        }

        public async Task<PartnerClinicDto?> CreatePartnerClinicAsync(SavePartnerClinicDto dto)
        {
            var resp = await _http.PostAsJsonAsync("api/operations/partner-clinics", dto);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<PartnerClinicDto>() : null;
        }

        public async Task<PartnerClinicDto?> UpdatePartnerClinicAsync(Guid id, SavePartnerClinicDto dto)
        {
            var resp = await _http.PutAsJsonAsync($"api/operations/partner-clinics/{id}", dto);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<PartnerClinicDto>() : null;
        }

        public async Task<bool> DeletePartnerClinicAsync(Guid id)
        {
            var resp = await _http.DeleteAsync($"api/operations/partner-clinics/{id}");
            return resp.IsSuccessStatusCode;
        }

        public async Task<List<ServiceTypeDto>> GetServiceTypesAsync()
        {
            return await _http.GetFromJsonAsync<List<ServiceTypeDto>>("api/operations/service-types") ?? new();
        }

        public async Task<List<ServiceTypeDto>> SeedDefaultServiceTypesAsync()
        {
            var resp = await _http.PostAsync("api/operations/service-types/seed-defaults", null);
            return resp.IsSuccessStatusCode ? (await resp.Content.ReadFromJsonAsync<List<ServiceTypeDto>>() ?? new()) : new();
        }

        public async Task<ServiceTypeDto?> CreateServiceTypeAsync(SaveServiceTypeDto dto)
        {
            var resp = await _http.PostAsJsonAsync("api/operations/service-types", dto);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<ServiceTypeDto>() : null;
        }

        public async Task<ServiceTypeDto?> UpdateServiceTypeAsync(Guid id, SaveServiceTypeDto dto)
        {
            var resp = await _http.PutAsJsonAsync($"api/operations/service-types/{id}", dto);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<ServiceTypeDto>() : null;
        }

        public async Task<bool> DeleteServiceTypeAsync(Guid id)
        {
            var resp = await _http.DeleteAsync($"api/operations/service-types/{id}");
            return resp.IsSuccessStatusCode;
        }

        public async Task<List<ProfessionalCommissionConfigDto>> GetProfessionalsConfigAsync()
        {
            return await _http.GetFromJsonAsync<List<ProfessionalCommissionConfigDto>>("api/operations/professionals") ?? new();
        }

        public async Task<ProfessionalCommissionConfigDto?> UpdateProfessionalCommissionAsync(string userId, UpdateProfessionalCommissionDto dto)
        {
            var resp = await _http.PutAsJsonAsync($"api/operations/professionals/{Uri.EscapeDataString(userId)}/commission", dto);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<ProfessionalCommissionConfigDto>() : null;
        }

        public async Task<ProfessionalCommissionReportDto?> GetCommissionReportAsync(DateTime start, DateTime end, string? professionalId = null)
        {
            var url = $"api/operations/commissions/report?start={start:yyyy-MM-dd}&end={end:yyyy-MM-dd}";
            if (!string.IsNullOrWhiteSpace(professionalId))
                url += $"&professionalId={Uri.EscapeDataString(professionalId)}";

            return await _http.GetFromJsonAsync<ProfessionalCommissionReportDto>(url);
        }

        public async Task<byte[]?> DownloadCommissionReportCsvAsync(DateTime start, DateTime end, string? professionalId = null)
        {
            var url = $"api/operations/commissions/report/csv?start={start:yyyy-MM-dd}&end={end:yyyy-MM-dd}";
            if (!string.IsNullOrWhiteSpace(professionalId))
                url += $"&professionalId={Uri.EscapeDataString(professionalId)}";

            var resp = await _http.GetAsync(url);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadAsByteArrayAsync() : null;
        }

        public async Task<ClinicalClosingReportDto?> GetClinicalClosingReportAsync(DateTime start, DateTime end, string? professionalId = null, Guid? partnerClinicId = null)
        {
            var url = $"api/operations/closing-report?start={start:yyyy-MM-dd}&end={end:yyyy-MM-dd}";
            if (!string.IsNullOrWhiteSpace(professionalId))
                url += $"&professionalId={Uri.EscapeDataString(professionalId)}";
            if (partnerClinicId.HasValue)
                url += $"&partnerClinicId={partnerClinicId.Value}";

            return await _http.GetFromJsonAsync<ClinicalClosingReportDto>(url);
        }

        public async Task<HomeCareSettingsDto?> GetHomeCareSettingsAsync()
        {
            return await _http.GetFromJsonAsync<HomeCareSettingsDto>("api/operations/homecare/settings");
        }

        public async Task<HomeCareSettingsDto?> UpdateHomeCareSettingsAsync(HomeCareSettingsDto dto)
        {
            var resp = await _http.PutAsJsonAsync("api/operations/homecare/settings", dto);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<HomeCareSettingsDto>() : null;
        }

        public async Task<HomeCareDistanceResponseDto?> EstimateHomeCareDistanceAsync(HomeCareDistanceRequestDto request)
        {
            var resp = await _http.PostAsJsonAsync("api/operations/homecare/estimate-distance", request);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<HomeCareDistanceResponseDto>() : null;
        }
    }
}
