namespace PetFlow.Domain.Entities
{
    public class AuditLog
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid? TenantId { get; set; }
        public string? UserId { get; set; }
        public string? UserFullName { get; set; }
        public string Action { get; set; } = string.Empty; // Login, Logout, Create, Update, Delete
        public string EntityName { get; set; } = string.Empty; // Patient, Appointment, etc.
        public string? EntityId { get; set; }
        public string? Description { get; set; }
        public string? OldValues { get; set; } // JSON string
        public string? NewValues { get; set; } // JSON string
        public string? IpAddress { get; set; }
        public DateTime Timestamp { get; set; } = DateTime.UtcNow;
    }
}
