using System.Net.Http.Headers;
using System.Net.Http.Json;
using PetFlow.Shared.DTOs.Copilot;

namespace PetFlow.Blazor.Services
{
    public interface ICopilotClientService
    {
        Task<CopilotChatResponseDto?> ChatAsync(CopilotChatRequestDto request);
        Task<CopilotChatResponseDto?> SendVoiceEvolutionAsync(byte[] audioBytes, string contentType, Guid? activePatientId, string? extraContext = null);
        Task<CopilotChatResponseDto?> SendVisionImageAsync(byte[] imageBytes, string contentType, string mode, Guid? activePatientId, string? prompt = null);
        Task<PatientBriefingDto?> GetPatientBriefingAsync(Guid patientId);
        Task<ExecuteCopilotActionResponseDto?> ExecuteActionAsync(ExecuteCopilotActionRequestDto request);
        Task<AiGovernanceOverviewDto?> GetGovernanceOverviewAsync();
        Task<AiQuotaStatusDto?> UpdateOwnTenantLimitsAsync(UpdateTenantAiLimitDto dto);
        Task<AiQuotaStatusDto?> UpdateTenantLimitsAsync(Guid tenantId, UpdateTenantAiLimitDto dto);
    }

    public class CopilotClientService : ICopilotClientService
    {
        private readonly HttpClient _http;

        public CopilotClientService(HttpClient http)
        {
            _http = http;
        }

        public async Task<CopilotChatResponseDto?> ChatAsync(CopilotChatRequestDto request)
        {
            var resp = await _http.PostAsJsonAsync("api/copilot/chat", request);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<CopilotChatResponseDto>() : null;
        }

        public async Task<CopilotChatResponseDto?> SendVoiceEvolutionAsync(byte[] audioBytes, string contentType, Guid? activePatientId, string? extraContext = null)
        {
            using var content = new MultipartFormDataContent();
            var fileContent = new ByteArrayContent(audioBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            content.Add(fileContent, "audio", "voice.webm");

            if (activePatientId.HasValue)
                content.Add(new StringContent(activePatientId.Value.ToString()), "activePatientId");
            if (!string.IsNullOrWhiteSpace(extraContext))
                content.Add(new StringContent(extraContext), "extraContext");

            var resp = await _http.PostAsync("api/copilot/voice-evolution", content);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<CopilotChatResponseDto>() : null;
        }

        public async Task<CopilotChatResponseDto?> SendVisionImageAsync(byte[] imageBytes, string contentType, string mode, Guid? activePatientId, string? prompt = null)
        {
            using var content = new MultipartFormDataContent();
            var fileContent = new ByteArrayContent(imageBytes);
            fileContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            content.Add(fileContent, "image", "capture.jpg");
            content.Add(new StringContent(mode), "mode");

            if (activePatientId.HasValue)
                content.Add(new StringContent(activePatientId.Value.ToString()), "activePatientId");
            if (!string.IsNullOrWhiteSpace(prompt))
                content.Add(new StringContent(prompt), "prompt");

            var resp = await _http.PostAsync("api/copilot/vision", content);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<CopilotChatResponseDto>() : null;
        }

        public async Task<PatientBriefingDto?> GetPatientBriefingAsync(Guid patientId)
        {
            return await _http.GetFromJsonAsync<PatientBriefingDto>($"api/copilot/patient-briefing/{patientId}");
        }

        public async Task<ExecuteCopilotActionResponseDto?> ExecuteActionAsync(ExecuteCopilotActionRequestDto request)
        {
            var resp = await _http.PostAsJsonAsync("api/copilot/execute-action", request);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<ExecuteCopilotActionResponseDto>() : null;
        }

        public async Task<AiGovernanceOverviewDto?> GetGovernanceOverviewAsync()
        {
            return await _http.GetFromJsonAsync<AiGovernanceOverviewDto>("api/copilot/governance");
        }

        public async Task<AiQuotaStatusDto?> UpdateOwnTenantLimitsAsync(UpdateTenantAiLimitDto dto)
        {
            var resp = await _http.PutAsJsonAsync("api/copilot/governance/limits", dto);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<AiQuotaStatusDto>() : null;
        }

        public async Task<AiQuotaStatusDto?> UpdateTenantLimitsAsync(Guid tenantId, UpdateTenantAiLimitDto dto)
        {
            var resp = await _http.PutAsJsonAsync($"api/copilot/governance/tenants/{tenantId}/limits", dto);
            return resp.IsSuccessStatusCode ? await resp.Content.ReadFromJsonAsync<AiQuotaStatusDto>() : null;
        }
    }
}
