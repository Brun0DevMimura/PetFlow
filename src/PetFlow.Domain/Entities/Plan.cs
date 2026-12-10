using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Enums;

namespace PetFlow.Domain.Entities
{
    public class Plan
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [Range(0, 999999.99)]
        public decimal Price { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        public bool Active { get; set; } = true;

        public PlanType Type { get; set; } = PlanType.Monthly;

        public int? DefaultSessionsCount { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Multi-tenancy
        [Required]
        public Guid TenantId { get; set; }
    }
}
