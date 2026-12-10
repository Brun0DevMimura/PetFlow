using System.Text.RegularExpressions;

namespace PetFlow.Shared.Utils
{
    /// <summary>
    /// AI-04 & LGPD Art. 11: Helpers de sanitização de dados pessoais (PII), cota por plano e estimativa de custo de tokens.
    /// </summary>
    public static class AiGovernanceHelper
    {
        private static readonly Regex CpfRegex = new(@"\b\d{3}\.?\d{3}\.?\d{3}-?\d{2}\b", RegexOptions.Compiled);
        private static readonly Regex EmailRegex = new(@"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b", RegexOptions.Compiled);
        private static readonly Regex RgRegex = new(@"\b\d{1,2}\.?\d{3}\.?\d{3}-?[0-9Xx]\b", RegexOptions.Compiled);

        /// <summary>
        /// Retorna o limite mensal padrão de créditos de IA por plano (especificação AI-04).
        /// </summary>
        public static int GetDefaultMonthlyCreditsForPlan(string? subscriptionPlan)
        {
            return (subscriptionPlan ?? "Trial").Trim().ToLowerInvariant() switch
            {
                "enterprise" => 1500,
                "pro" => 300,
                "starter" => 20,
                _ => 30 // Trial
            };
        }

        /// <summary>
        /// Resolve o limite efetivo de créditos considerando override manual no Tenant.
        /// </summary>
        public static int ResolveEffectiveMonthlyLimit(string? subscriptionPlan, int? customOverride)
        {
            if (customOverride.HasValue && customOverride.Value >= 0)
                return customOverride.Value;

            return GetDefaultMonthlyCreditsForPlan(subscriptionPlan);
        }

        /// <summary>
        /// Estima o custo em USD para modelos Gemini 2.5 Flash (Input ~$0.15/1M, Output ~$0.60/1M).
        /// </summary>
        public static decimal EstimateCostUsd(int inputTokens, int outputTokens, string? modelName = null)
        {
            var isPro = (modelName ?? "").Contains("pro", StringComparison.OrdinalIgnoreCase);
            var inputRatePerMillion = isPro ? 1.25m : 0.15m;
            var outputRatePerMillion = isPro ? 5.00m : 0.60m;

            var cost = (Math.Max(0, inputTokens) / 1_000_000m * inputRatePerMillion)
                     + (Math.Max(0, outputTokens) / 1_000_000m * outputRatePerMillion);

            return Math.Round(cost, 6);
        }

        /// <summary>
        /// Extrai apenas o primeiro nome do paciente para minimizar PII enviado à LLM (LGPD Art. 11).
        /// </summary>
        public static string GetFirstNameOnly(string? fullName)
        {
            if (string.IsNullOrWhiteSpace(fullName)) return "Paciente";
            var parts = fullName.Trim().Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return parts.Length > 0 ? parts[0] : "Paciente";
        }

        /// <summary>
        /// Remove padrões de CPF, RG e E-mail de textos clínicos antes de enviar à LLM externa.
        /// </summary>
        public static string RedactSensitivePii(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var sanitized = CpfRegex.Replace(text, "[CPF_OMITIDO]");
            sanitized = EmailRegex.Replace(sanitized, "[EMAIL_OMITIDO]");
            sanitized = RgRegex.Replace(sanitized, "[RG_OMITIDO]");
            return sanitized;
        }

        public static int? CalculateAge(DateTime? birthDate)
        {
            if (!birthDate.HasValue) return null;
            var today = DateTime.Today;
            var age = today.Year - birthDate.Value.Year;
            if (birthDate.Value.Date > today.AddYears(-age)) age--;
            return age >= 0 && age <= 120 ? age : null;
        }
    }
}
