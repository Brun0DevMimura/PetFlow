using System;
using System.Collections.Generic;

namespace PetFlow.Shared.DTOs.SaaS
{
    public class SaaSOverviewDto
    {
        public int TotalStudios { get; set; }
        public int ActiveStudios { get; set; }
        public int QuarantineStudios { get; set; }
        public int OverdueStudios { get; set; }
        public int GracePeriodStudios { get; set; }
        public int TrialStudios { get; set; }

        public decimal MonthlyRecurringRevenue { get; set; } // MRR
        public decimal AnnualRecurringRevenue { get; set; }  // ARR
        public decimal AverageTicket { get; set; }

        public int ChurnRiskCount { get; set; }
        public int UpsellOpportunityCount { get; set; }

        public List<SaaSPlanDistributionDto> PlanDistribution { get; set; } = new();
        public SaaSOnboardingFunnelDto OnboardingFunnel { get; set; } = new();
    }

    public class SaaSPlanDistributionDto
    {
        public string PlanName { get; set; } = string.Empty;
        public int StudiosCount { get; set; }
        public decimal MonthlyRevenue { get; set; }
        public double PercentageOfTotal { get; set; }
    }

    public class SaaSOnboardingFunnelDto
    {
        public int TotalStudios { get; set; }
        public int WithTeam { get; set; }
        public int WithPatients { get; set; }
        public int WithAppointments { get; set; }
        public int FullyOnboarded { get; set; }
        public double OnboardingRatePercentage { get; set; }
    }

    public class StudioSaaSDetailDto
    {
        public Guid TenantId { get; set; }
        public string TenantName { get; set; } = string.Empty;
        public string? Document { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string BusinessType { get; set; } = string.Empty;

        // Billing & Planos
        public string SubscriptionPlan { get; set; } = string.Empty;
        public string SubscriptionStatus { get; set; } = string.Empty;
        public DateTime? SubscriptionDueDate { get; set; }
        public decimal EffectivePrice { get; set; }
        public decimal? CustomSubscriptionPrice { get; set; }
        public decimal DiscountPercentage { get; set; }
        public DateTime? DiscountUntil { get; set; }
        public DateTime? TrialEndDate { get; set; }

        // Capacidade & Usuários
        public int MaxUsers { get; set; }
        public int CurrentUsersCount { get; set; }
        public int QuotaUsagePercentage { get; set; }
        public bool IsQuotaNearOrFull { get; set; }

        // Atividade Operacional
        public int TotalPatientsCount { get; set; }
        public int TotalAppointmentsCount { get; set; }
        public int RecentAppointmentsCount7Days { get; set; }
        public int TotalInstructorsCount { get; set; }
        public DateTime? LastAppointmentDate { get; set; }
        public DateTime CreatedAt { get; set; }

        // Termômetro de Adoção de Módulos (ADM-12)
        public bool HasAgenda { get; set; }
        public bool HasFinancial { get; set; }
        public bool HasAnamnese { get; set; }
        public bool HasEvolution { get; set; }
        public int ModulesAdoptedCount => (HasAgenda ? 1 : 0) + (HasFinancial ? 1 : 0) + (HasAnamnese ? 1 : 0) + (HasEvolution ? 1 : 0);

        // Saúde & Churn (ADM-06)
        public string HealthStatus { get; set; } = "Saudável"; // Saudável, Atenção, Risco de Churn, Carência, Bloqueado, Quarentena
        public bool IsInGracePeriod { get; set; }
        public int GraceDaysRemaining { get; set; }
        public bool IsPaywallBlocked { get; set; }
        public int DaysUntilDueOrOverdue { get; set; }

        // Quarentena
        public bool IsInQuarantine { get; set; }
        public DateTime? ScheduledDeletionDate { get; set; }
    }

    public class UpdateStudioBillingRequest
    {
        public string SubscriptionPlan { get; set; } = string.Empty;
        public string SubscriptionStatus { get; set; } = string.Empty;
        public DateTime? SubscriptionDueDate { get; set; }
        public decimal? CustomSubscriptionPrice { get; set; }
        public decimal DiscountPercentage { get; set; }
        public DateTime? DiscountUntil { get; set; }
        public int MaxUsers { get; set; }
    }

    public class TenantBillingStatusDto
    {
        public Guid TenantId { get; set; }
        public string TenantName { get; set; } = string.Empty;
        public string SubscriptionPlan { get; set; } = string.Empty;
        public string SubscriptionStatus { get; set; } = string.Empty;
        public DateTime? SubscriptionDueDate { get; set; }
        public bool IsInGracePeriod { get; set; }
        public int GraceDaysRemaining { get; set; }
        public bool IsBlocked { get; set; }
        public string? BlockReason { get; set; }
        public decimal EffectivePrice { get; set; }
        public string? SupportWhatsAppUrl { get; set; }
    }
}
