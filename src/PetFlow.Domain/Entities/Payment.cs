using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Enums;

namespace PetFlow.Domain.Entities
{
    public class Payment
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public Guid TenantId { get; set; }

        [Required]
        public Guid PatientId { get; set; }
        public Patient? Patient { get; set; }

        public Guid? PatientPlanId { get; set; }
        public PatientPlan? PatientPlan { get; set; }

        [Required]
        [Range(0, 999999.99)]
        public decimal Amount { get; set; }

        [Required]
        public DateTime DueDate { get; set; }

        public DateTime? PaidAt { get; set; }

        public PaymentStatus Status { get; set; } = PaymentStatus.Pending;

        // FIN-04 / FIN-07: Categorização e vínculo com PDV/Produtos
        public PaymentCategory Category { get; set; } = PaymentCategory.Plan;
        public Guid? ProductId { get; set; }
        public Product? Product { get; set; }
        public int Quantity { get; set; } = 1;

        [MaxLength(200)]
        public string? Description { get; set; }

        public string? PaymentMethod { get; set; }
        
        [MaxLength(500)]
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}
