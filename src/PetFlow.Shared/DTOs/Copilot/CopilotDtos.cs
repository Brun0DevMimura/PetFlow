using System.ComponentModel.DataAnnotations;

namespace PetFlow.Shared.DTOs.Copilot
{
    public class CopilotHistoryMessageDto
    {
        public string Role { get; set; } = "user"; // "user" | "assistant"
        public string Content { get; set; } = string.Empty;
    }

    public class CopilotChatRequestDto
    {
        public string? Message { get; set; }
        public string? CurrentRoute { get; set; }
        public Guid? ActivePatientId { get; set; }
        public bool SkipTools { get; set; } = false;
        public string? QuickAutomationKey { get; set; }
        public List<CopilotHistoryMessageDto> History { get; set; } = new();
    }

    public class CopilotActionCardDto
    {
        public string ActionType { get; set; } = string.Empty; // CreateAppointment, RescheduleAppointment, CompleteWithEvolution, ConfirmPayment, CreatePatientFromPaper, SaveExamSummary, NavigateTo
        public string Title { get; set; } = string.Empty;
        public string Subtitle { get; set; } = string.Empty;
        public string PayloadJson { get; set; } = "{}";
        public bool IsExecuted { get; set; }
        public string? ExecutionResultMessage { get; set; }
    }

    public class CopilotChatResponseDto
    {
        public string ReplyText { get; set; } = string.Empty;
        public string? TranscribedAudioText { get; set; }
        public List<CopilotActionCardDto> ActionCards { get; set; } = new();
        public int UsedMonthlyQuota { get; set; }
        public int MonthlyQuotaLimit { get; set; }
        public int RemainingMonthlyQuota => Math.Max(0, MonthlyQuotaLimit - UsedMonthlyQuota);
        public bool QuotaExceeded { get; set; }
        public bool IsAiDisabled { get; set; }
        public bool IsAutomation { get; set; }
        public string ExecutionOrigin { get; set; } = "IA"; // "Automacao" | "IA"
        public string? ProviderUsed { get; set; }
    }

    public class ExecuteCopilotActionRequestDto
    {
        [Required]
        public string ActionType { get; set; } = string.Empty;
        [Required]
        public string PayloadJson { get; set; } = "{}";
    }

    public class ExecuteCopilotActionResponseDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public string? NavigateUrl { get; set; }
    }

    public class PatientBriefingDto
    {
        public Guid PatientId { get; set; }
        public string PatientFirstName { get; set; } = string.Empty;
        public string SummaryMarkdown { get; set; } = string.Empty;
        public int RemainingMonthlyQuota { get; set; }
    }

    // AI-04: Governança & Tela de Controle de Limites de IA
    public class AiQuotaStatusDto
    {
        public Guid TenantId { get; set; }
        public string TenantName { get; set; } = string.Empty;
        public string SubscriptionPlan { get; set; } = "Trial";
        public bool IsAiEnabled { get; set; } = true;
        public int MonthlyLimit { get; set; }
        public bool HasCustomOverride { get; set; }
        public int UsedThisMonth { get; set; }
        public int RemainingThisMonth => Math.Max(0, MonthlyLimit - UsedThisMonth);
        public long TotalInputTokens { get; set; }
        public long TotalOutputTokens { get; set; }
        public decimal EstimatedCostUsd { get; set; }
        public Dictionary<string, int> UsageByFeature { get; set; } = new();
    }

    public class UpdateTenantAiLimitDto
    {
        public int? MonthlyAiCreditsLimit { get; set; } // null = volta ao padrão do plano
        public bool IsAiEnabled { get; set; } = true;
    }

    public class AiUsageLogDto
    {
        public Guid Id { get; set; }
        public string UserName { get; set; } = string.Empty;
        public string FeatureType { get; set; } = string.Empty;
        public string ModelName { get; set; } = string.Empty;
        public int InputTokens { get; set; }
        public int OutputTokens { get; set; }
        public decimal EstimatedCostUsd { get; set; }
        public bool Success { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class AiGovernanceOverviewDto
    {
        public AiQuotaStatusDto CurrentTenant { get; set; } = new();
        public List<AiUsageLogDto> RecentLogs { get; set; } = new();
        public List<AiQuotaStatusDto>? AllTenants { get; set; } // Preenchido apenas para SuperAdmin
    }
}
