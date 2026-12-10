using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Enums;

namespace PetFlow.Domain.Entities
{
    public class PetPlan
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        [Required]
        [MaxLength(120)]
        public string Name { get; set; } = string.Empty; // Ex: Pacote 4 Banhos/Mês (Porte P)

        [MaxLength(500)]
        public string? Description { get; set; }

        public int IncludedCredits { get; set; } = 4;
        public int ValidityDays { get; set; } = 30;
        public PetSize? ApplicableSize { get; set; }
        public decimal Price { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public class PetPlanSubscription
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        public Guid OwnerId { get; set; }
        public virtual Owner Owner { get; set; } = null!;

        public Guid PetId { get; set; }
        public virtual Pet Pet { get; set; } = null!;

        public Guid PetPlanId { get; set; }
        public virtual PetPlan PetPlan { get; set; } = null!;

        public int TotalCredits { get; set; }
        public int UsedCredits { get; set; } = 0;

        public DateTime StartDate { get; set; } = DateTime.UtcNow;
        public DateTime ExpirationDate { get; set; }
        public PetPlanStatus Status { get; set; } = PetPlanStatus.Active;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public int RemainingCredits => Math.Max(0, TotalCredits - UsedCredits);
    }
}

