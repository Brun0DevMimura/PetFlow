namespace PetFlow.Domain.Entities
{
    public class SystemNotification
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public string Title { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string Type { get; set; } = "Info"; // Info, Warning, Alert, Update
        public Guid? TargetTenantId { get; set; } // Null if it targets all tenants
        public DateTime? ExpiresAt { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsMaintenance { get; set; } = false;
        public bool Active { get; set; } = true;
    }
}
