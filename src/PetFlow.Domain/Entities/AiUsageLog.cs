using System.ComponentModel.DataAnnotations;

namespace PetFlow.Domain.Entities
{
    /// <summary>
    /// AI-04: Auditoria de consumo, tokens e custo estimado por requisição de IA (meufis.io Copilot).
    /// </summary>
    public class AiUsageLog
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        [Required]
        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        [Required]
        [MaxLength(50)]
        public string FeatureType { get; set; } = "ChatText"; // ChatText, VoiceEvolution, PatientBriefing, VisionDocument, VisionPaperForm, VisionPayment

        [MaxLength(80)]
        public string ModelName { get; set; } = "gemini-2.5-flash";

        public int InputTokens { get; set; }
        public int OutputTokens { get; set; }
        public decimal EstimatedCostUsd { get; set; }
        public bool Success { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
