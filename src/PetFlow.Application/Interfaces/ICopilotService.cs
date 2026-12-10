using PetFlow.Shared.DTOs.Copilot;

namespace PetFlow.Application.Interfaces
{
    public interface ICopilotService
    {
        Task<CopilotChatResponseDto> ChatAsync(CopilotChatRequestDto request, CancellationToken ct = default);
        Task<CopilotChatResponseDto> ProcessVoiceEvolutionAsync(byte[] audioBytes, string contentType, Guid? activePatientId, string? extraContext, CancellationToken ct = default);
        Task<CopilotChatResponseDto> ProcessVisionAsync(byte[] imageBytes, string contentType, string visionMode, Guid? activePatientId, string? prompt, CancellationToken ct = default);
        Task<PatientBriefingDto> GetPatientBriefingAsync(Guid patientId, CancellationToken ct = default);
        Task<ExecuteCopilotActionResponseDto> ExecuteActionAsync(ExecuteCopilotActionRequestDto request, CancellationToken ct = default);
        Task<AiGovernanceOverviewDto> GetGovernanceOverviewAsync(bool includeAllTenants, CancellationToken ct = default);
        Task<AiQuotaStatusDto?> UpdateTenantAiLimitAsync(Guid targetTenantId, UpdateTenantAiLimitDto dto, CancellationToken ct = default);
    }
}
