using System.ComponentModel.DataAnnotations;

namespace PetFlow.Domain.Entities
{
    /// <summary>
    /// NOTIF-01 / INT-06 / DASH-01: Registro unificado de notificações In-App, Web Push e E-mail por Tenant.
    /// </summary>
    public class AppNotification
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        /// <summary>
        /// Se null, é visível para toda a equipe do estúdio.
        /// </summary>
        [MaxLength(450)]
        public string? TargetUserId { get; set; }

        public Guid? PatientId { get; set; }

        [Required]
        [MaxLength(20)]
        public string Channel { get; set; } = "InApp"; // InApp, Email, WebPush

        [Required]
        [MaxLength(30)]
        public string Category { get; set; } = "System"; // Appointment, Birthday, Finance, System

        [Required]
        [MaxLength(160)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [MaxLength(1000)]
        public string Message { get; set; } = string.Empty;

        [MaxLength(250)]
        public string? ActionUrl { get; set; }

        [Required]
        [MaxLength(20)]
        public string Status { get; set; } = "Sent"; // Pending, Sent, Delivered, Read, Failed

        [MaxLength(500)]
        public string? ErrorMessage { get; set; }

        public DateTime? ReadAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// P3 / TH2-22: Preferências individuais de notificação por usuário (8 alertas habilitáveis/desabilitáveis).
    /// </summary>
    public class NotificationPreference
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        [Required]
        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        public bool NextAppointmentEnabled { get; set; } = true;
        public bool BirthdayEnabled { get; set; } = true;
        public bool PaymentOverdueEnabled { get; set; } = true;
        public bool PlanRenewalEnabled { get; set; } = true;
        public bool PendingEvolutionEnabled { get; set; } = true;
        public bool HomeCareDepartureEnabled { get; set; } = true;
        public bool ChurnRiskEnabled { get; set; } = true;
        public bool PendingContractEnabled { get; set; } = true;

        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }
}
