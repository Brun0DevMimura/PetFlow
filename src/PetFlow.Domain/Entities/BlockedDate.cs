using System;

namespace PetFlow.Domain.Entities
{
    public class BlockedDate
    {
        public Guid Id { get; set; }
        public Guid TenantId { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string Description { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
