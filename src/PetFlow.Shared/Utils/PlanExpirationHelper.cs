using System;

namespace PetFlow.Shared.Utils
{
    public enum PlanExpirationStatus
    {
        Active,          // Saudável / em dia
        Attention,       // 4 a 7 dias para vencer
        Critical,        // 0 a 3 dias para vencer ou última sessão
        Expired,         // Prazo expirado ou sessões esgotadas
        Inactive         // Plano inativo / arquivado
    }

    public class PlanExpirationInfo
    {
        public PlanExpirationStatus Status { get; set; }
        public string Label { get; set; } = string.Empty;
        public string ShortLabel { get; set; } = string.Empty;
        public int? DaysRemaining { get; set; }
        public int? SessionsRemaining { get; set; }
        public bool IsExpired => Status == PlanExpirationStatus.Expired;
        public bool NeedsAttention => Status == PlanExpirationStatus.Critical || Status == PlanExpirationStatus.Expired;

        // Estilos semânticos Adaptive Kinetic / Tailwind
        public string BadgeClass { get; set; } = string.Empty;
        public string BorderClass { get; set; } = string.Empty;
        public string IconColorClass { get; set; } = string.Empty;
    }

    public static class PlanExpirationHelper
    {
        public static PlanExpirationInfo Evaluate(
            DateTime? endDate, 
            int? totalSessions, 
            int usedSessions, 
            bool active = true, 
            DateTime? referenceDate = null)
        {
            var today = (referenceDate ?? DateTime.Today).Date;

            if (!active)
            {
                return new PlanExpirationInfo
                {
                    Status = PlanExpirationStatus.Inactive,
                    Label = "Inativo",
                    ShortLabel = "Inativo",
                    DaysRemaining = null,
                    SessionsRemaining = totalSessions.HasValue ? Math.Max(0, totalSessions.Value - usedSessions) : null,
                    BadgeClass = "bg-slate-100 text-slate-600 dark:bg-slate-800 dark:text-slate-400 border border-slate-200 dark:border-slate-700",
                    BorderClass = "border-slate-200 dark:border-slate-700",
                    IconColorClass = "text-slate-400"
                };
            }

            int? sessionsRemaining = totalSessions.HasValue ? Math.Max(0, totalSessions.Value - usedSessions) : null;
            bool sessionsExhausted = totalSessions.HasValue && usedSessions >= totalSessions.Value;

            // Se as sessões acabaram
            if (sessionsExhausted)
            {
                return new PlanExpirationInfo
                {
                    Status = PlanExpirationStatus.Expired,
                    Label = "Sessões esgotadas",
                    ShortLabel = "Esgotado",
                    DaysRemaining = endDate.HasValue ? (int)(endDate.Value.Date - today).TotalDays : null,
                    SessionsRemaining = 0,
                    BadgeClass = "bg-rose-50 text-rose-700 dark:bg-rose-950/40 dark:text-rose-400 border border-rose-200 dark:border-rose-900/50",
                    BorderClass = "border-rose-300 dark:border-rose-800",
                    IconColorClass = "text-rose-600"
                };
            }

            // Se tem data de fim definida
            if (endDate.HasValue)
            {
                var end = endDate.Value.Date;
                var daysRemaining = (int)(end - today).TotalDays;

                if (daysRemaining < 0)
                {
                    int daysAgo = Math.Abs(daysRemaining);
                    return new PlanExpirationInfo
                    {
                        Status = PlanExpirationStatus.Expired,
                        Label = daysAgo == 1 ? "Venceu ontem" : $"Venceu há {daysAgo} dias",
                        ShortLabel = $"Vencido ({daysAgo}d)",
                        DaysRemaining = daysRemaining,
                        SessionsRemaining = sessionsRemaining,
                        BadgeClass = "bg-rose-50 text-rose-700 dark:bg-rose-950/40 dark:text-rose-400 border border-rose-200 dark:border-rose-900/50",
                        BorderClass = "border-rose-300 dark:border-rose-800",
                        IconColorClass = "text-rose-600"
                    };
                }

                if (daysRemaining == 0)
                {
                    return new PlanExpirationInfo
                    {
                        Status = PlanExpirationStatus.Critical,
                        Label = "Vence hoje!",
                        ShortLabel = "Vence hoje",
                        DaysRemaining = 0,
                        SessionsRemaining = sessionsRemaining,
                        BadgeClass = "bg-amber-50 text-amber-800 dark:bg-amber-950/40 dark:text-amber-400 border border-amber-300 dark:border-amber-800",
                        BorderClass = "border-amber-400 dark:border-amber-700",
                        IconColorClass = "text-amber-600"
                    };
                }

                if (daysRemaining == 1)
                {
                    return new PlanExpirationInfo
                    {
                        Status = PlanExpirationStatus.Critical,
                        Label = "Vence amanhã",
                        ShortLabel = "Vence amanhã",
                        DaysRemaining = 1,
                        SessionsRemaining = sessionsRemaining,
                        BadgeClass = "bg-amber-50 text-amber-800 dark:bg-amber-950/40 dark:text-amber-400 border border-amber-300 dark:border-amber-800",
                        BorderClass = "border-amber-400 dark:border-amber-700",
                        IconColorClass = "text-amber-600"
                    };
                }

                if (daysRemaining <= 3 || (sessionsRemaining.HasValue && sessionsRemaining.Value == 1))
                {
                    string label = (sessionsRemaining.HasValue && sessionsRemaining.Value == 1 && daysRemaining > 3)
                        ? "Última sessão disponível"
                        : $"Vence em {daysRemaining} dias";

                    return new PlanExpirationInfo
                    {
                        Status = PlanExpirationStatus.Critical,
                        Label = label,
                        ShortLabel = $"{daysRemaining}d restantes",
                        DaysRemaining = daysRemaining,
                        SessionsRemaining = sessionsRemaining,
                        BadgeClass = "bg-amber-50 text-amber-800 dark:bg-amber-950/40 dark:text-amber-400 border border-amber-200 dark:border-amber-800",
                        BorderClass = "border-amber-300 dark:border-amber-700",
                        IconColorClass = "text-amber-600"
                    };
                }

                if (daysRemaining <= 7)
                {
                    return new PlanExpirationInfo
                    {
                        Status = PlanExpirationStatus.Attention,
                        Label = $"Vence em {daysRemaining} dias ({end:dd/MM})",
                        ShortLabel = $"{daysRemaining}d restantes",
                        DaysRemaining = daysRemaining,
                        SessionsRemaining = sessionsRemaining,
                        BadgeClass = "bg-amber-50/70 text-amber-700 dark:bg-amber-950/30 dark:text-amber-300 border border-amber-200/60 dark:border-amber-800/40",
                        BorderClass = "border-amber-200 dark:border-amber-800/60",
                        IconColorClass = "text-amber-500"
                    };
                }

                // Mais de 7 dias
                return new PlanExpirationInfo
                {
                    Status = PlanExpirationStatus.Active,
                    Label = $"Vence em {end:dd/MM/yyyy}",
                    ShortLabel = $"{end:dd/MM}",
                    DaysRemaining = daysRemaining,
                    SessionsRemaining = sessionsRemaining,
                    BadgeClass = "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/40 dark:text-emerald-400 border border-emerald-200 dark:border-emerald-800",
                    BorderClass = "border-emerald-200 dark:border-emerald-800",
                    IconColorClass = "text-emerald-600"
                };
            }

            // Sem EndDate (recorrência contínua ou avulso)
            if (sessionsRemaining.HasValue && sessionsRemaining.Value == 1)
            {
                return new PlanExpirationInfo
                {
                    Status = PlanExpirationStatus.Critical,
                    Label = "Última sessão disponível",
                    ShortLabel = "Última sessão",
                    DaysRemaining = null,
                    SessionsRemaining = 1,
                    BadgeClass = "bg-amber-50 text-amber-800 dark:bg-amber-950/40 dark:text-amber-400 border border-amber-200 dark:border-amber-800",
                    BorderClass = "border-amber-300 dark:border-amber-700",
                    IconColorClass = "text-amber-600"
                };
            }

            return new PlanExpirationInfo
            {
                Status = PlanExpirationStatus.Active,
                Label = "Plano ativo",
                ShortLabel = "Ativo",
                DaysRemaining = null,
                SessionsRemaining = sessionsRemaining,
                BadgeClass = "bg-emerald-50 text-emerald-700 dark:bg-emerald-950/40 dark:text-emerald-400 border border-emerald-200 dark:border-emerald-800",
                BorderClass = "border-emerald-200 dark:border-emerald-800",
                IconColorClass = "text-emerald-600"
            };
        }
    }
}
