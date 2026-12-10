using System;

namespace PetFlow.Domain.Entities
{
    public class MessageTemplate
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }
        public AppointmentStatus Status { get; set; }
        public string Content { get; set; } = string.Empty;
        public bool Active { get; set; } = true;
    }
}
