using System;

namespace PetFlow.Domain.Entities
{
    public class SystemNotificationAcknowledgment
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid NotificationId { get; set; }
        public string UserId { get; set; } = string.Empty;
        public Guid TenantId { get; set; }
        public DateTime AcknowledgedAt { get; set; } = DateTime.UtcNow;
        
        // Navigation properties (optional but helpful)
        public SystemNotification Notification { get; set; } = null!;
        public ApplicationUser User { get; set; } = null!;
    }
}
