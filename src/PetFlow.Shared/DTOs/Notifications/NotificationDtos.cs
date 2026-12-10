using System.ComponentModel.DataAnnotations;

namespace PetFlow.Shared.DTOs.Notifications
{
    public class AppNotificationDto
    {
        public Guid Id { get; set; }
        public string? TargetUserId { get; set; }
        public Guid? PatientId { get; set; }
        public string Channel { get; set; } = "InApp";
        public string Category { get; set; } = "System";
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? ActionUrl { get; set; }
        public string Status { get; set; } = "Sent";
        public string? ErrorMessage { get; set; }
        public bool IsRead => ReadAt.HasValue || Status == "Read";
        public DateTime? ReadAt { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class CreateAppNotificationDto
    {
        public string? TargetUserId { get; set; }
        public Guid? PatientId { get; set; }
        public string Channel { get; set; } = "InApp";
        public string Category { get; set; } = "System";
        [Required]
        public string Title { get; set; } = string.Empty;
        [Required]
        public string Message { get; set; } = string.Empty;
        public string? ActionUrl { get; set; }
    }

    public class NotificationMetricsDashboardDto
    {
        public int DaysWindow { get; set; } = 30;
        public int TotalSent { get; set; }
        public int TotalReadOrDelivered { get; set; }
        public int TotalPending { get; set; }
        public int TotalFailed { get; set; }
        public int ReadRatePercent => TotalSent > 0 ? (int)Math.Round((double)TotalReadOrDelivered / TotalSent * 100) : 0;
        public int EmailCount { get; set; }
        public int InAppCount { get; set; }
        public int WebPushCount { get; set; }
        public int BirthdayNotificationsCount { get; set; }
        public List<AppNotificationDto> RecentItems { get; set; } = new();
    }

    public class ClientErrorReportDto
    {
        public string Message { get; set; } = string.Empty;
        public string? StackTrace { get; set; }
        public string? Route { get; set; }
        public string? UserAgent { get; set; }
    }

    // P3 / TH2-22: Preferências individuais das 8 notificações inteligentes
    public class NotificationPreferenceDto
    {
        public bool NextAppointmentEnabled { get; set; } = true;
        public bool BirthdayEnabled { get; set; } = true;
        public bool PaymentOverdueEnabled { get; set; } = true;
        public bool PlanRenewalEnabled { get; set; } = true;
        public bool PendingEvolutionEnabled { get; set; } = true;
        public bool HomeCareDepartureEnabled { get; set; } = true;
        public bool ChurnRiskEnabled { get; set; } = true;
        public bool PendingContractEnabled { get; set; } = true;
    }

    public class SmartNotificationItemDto
    {
        public string Type { get; set; } = string.Empty; // NextAppointment, Birthday, PaymentOverdue, PlanRenewal, PendingEvolution, HomeCareDeparture, ChurnRisk, PendingContract
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? Badge { get; set; }
        public Guid? AppointmentId { get; set; }
        public Guid? PatientId { get; set; }
        public string? PatientName { get; set; }
        public string? PatientPhone { get; set; }
        public string? WhatsAppUrl { get; set; }
        public string? WazeUrl { get; set; }
        public string? GoogleMapsUrl { get; set; }
        public string? ActionUrl { get; set; }
    }
}
