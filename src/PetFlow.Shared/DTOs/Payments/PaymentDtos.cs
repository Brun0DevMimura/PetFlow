using System.ComponentModel.DataAnnotations;

namespace PetFlow.Shared.DTOs.Payments
{
    public class PaymentDto
    {
        public Guid Id { get; set; }
        public Guid PatientId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string PatientPhone { get; set; } = string.Empty;
        public Guid? PatientPlanId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public DateTime DueDate { get; set; }
        public DateTime? PaidAt { get; set; }
        public string Status { get; set; } = "Pending";
        public string Category { get; set; } = "Plan";
        public Guid? ProductId { get; set; }
        public int Quantity { get; set; } = 1;
        public string? Description { get; set; }
        public string? PaymentMethod { get; set; }
        public string? Notes { get; set; }
    }

    public class CreatePaymentDto
    {
        [Required]
        public Guid PatientId { get; set; }
        public Guid? PatientPlanId { get; set; }
        public Guid? ProductId { get; set; }
        public int Quantity { get; set; } = 1;
        public string Category { get; set; } = "Plan";
        public string? Description { get; set; }
        [Required]
        public decimal Amount { get; set; }
        [Required]
        public DateTime DueDate { get; set; }
        public string Status { get; set; } = "Pending";
        public string? PaymentMethod { get; set; }
        public string? Notes { get; set; }
    }

    public class UpdatePaymentDto
    {
        [Required]
        public decimal Amount { get; set; }
        [Required]
        public DateTime DueDate { get; set; }
        public DateTime? PaidAt { get; set; }
        public string Status { get; set; } = "Pending";
        public string? PaymentMethod { get; set; }
        public string? Notes { get; set; }
    }
}
