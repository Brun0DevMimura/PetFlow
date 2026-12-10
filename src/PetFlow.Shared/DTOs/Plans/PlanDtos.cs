using System.ComponentModel.DataAnnotations;

namespace PetFlow.Shared.DTOs.Plans
{
    public class PlanDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public string? Description { get; set; }
        public int? DefaultSessionsCount { get; set; }
        public string Type { get; set; } = "Monthly"; // Using string for easy UI handling
        public bool Active { get; set; }
        public int ActiveStudentsCount { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class CreatePlanDto
    {
        [Required(ErrorMessage = "O nome do plano é obrigatório.")]
        [MaxLength(100, ErrorMessage = "O nome deve ter no máximo 100 caracteres.")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "O preço é obrigatório.")]
        [Range(0.01, 999999.99, ErrorMessage = "O preço deve ser maior que zero.")]
        public decimal Price { get; set; }

        [MaxLength(500, ErrorMessage = "A descrição deve ter no máximo 500 caracteres.")]
        public string? Description { get; set; }

        [Range(1, 365, ErrorMessage = "A quantidade de sessões deve estar entre 1 e 365.")]
        public int? DefaultSessionsCount { get; set; }

        public string Type { get; set; } = "Monthly";
        public bool Active { get; set; } = true;
    }

    public class UpdatePlanDto
    {
        public Guid Id { get; set; }

        [Required(ErrorMessage = "O nome do plano é obrigatório.")]
        [MaxLength(100, ErrorMessage = "O nome deve ter no máximo 100 caracteres.")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "O preço é obrigatório.")]
        [Range(0.01, 999999.99, ErrorMessage = "O preço deve ser maior que zero.")]
        public decimal Price { get; set; }

        [MaxLength(500, ErrorMessage = "A descrição deve ter no máximo 500 caracteres.")]
        public string? Description { get; set; }

        [Range(1, 365, ErrorMessage = "A quantidade de sessões deve estar entre 1 e 365.")]
        public int? DefaultSessionsCount { get; set; }

        public string Type { get; set; } = "Monthly";
        public bool Active { get; set; } = true;
    }

    public class PatientPlanDto
    {
        public Guid Id { get; set; }
        public Guid PatientId { get; set; }
        public Guid PlanId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public string? PlanDescription { get; set; }
        public decimal PlanPrice { get; set; }
        public decimal Price { get; set; }
        public int? TotalSessions { get; set; }
        public int UsedSessions { get; set; }
        public int? PaymentDay { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public bool Active { get; set; }
    }

    public class CreatePatientPlanDto
    {
        [Required]
        public Guid PatientId { get; set; }

        [Required]
        public Guid PlanId { get; set; }

        public decimal Price { get; set; }
        public int? TotalSessions { get; set; }
        public int UsedSessions { get; set; } = 0;
        public int? PaymentDay { get; set; }

        public DateTime StartDate { get; set; } = DateTime.UtcNow;
        public DateTime? EndDate { get; set; }
    }

    public class UpdatePatientPlanDto
    {
        [Required]
        public Guid Id { get; set; }

        public decimal Price { get; set; }
        public int? TotalSessions { get; set; }
        public int UsedSessions { get; set; } = 0;
        public int? PaymentDay { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public bool Active { get; set; }
    }

    public class RenewPatientPlanDto
    {
        [Required]
        public Guid CurrentPatientPlanId { get; set; }

        public DateTime StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public decimal Price { get; set; }
        public int? TotalSessions { get; set; }
        public int UsedSessions { get; set; } = 0;
        public int? PaymentDay { get; set; }

        /// <summary>
        /// Se true, encerra o ciclo anterior (Active = false)
        /// </summary>
        public bool DeactivatePreviousPlan { get; set; } = true;

        /// <summary>
        /// Se true, soma as sessões restantes do ciclo anterior ao TotalSessions do novo plano
        /// </summary>
        public bool CarryOverRemainingSessions { get; set; } = false;
    }

    public class RetroactiveSessionsCheckResultDto
    {
        public int CompletedOrAbsentCount { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public List<RetroactiveSessionItemDto> Sessions { get; set; } = new();
    }

    public class RetroactiveSessionItemDto
    {
        public Guid AppointmentId { get; set; }
        public DateTime Start { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? ServiceTypeName { get; set; }
        public string? ProfessionalName { get; set; }
    }

    // FIN-05: Vínculos ativos por plano, reajuste propagado e migração em massa
    public class PlanStudentLinkDto
    {
        public Guid PatientPlanId { get; set; }
        public Guid PatientId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string PatientPhone { get; set; } = string.Empty;
        public decimal CurrentPrice { get; set; }
        public int? TotalSessions { get; set; }
        public int UsedSessions { get; set; }
        public int? PaymentDay { get; set; }
        public DateTime StartDate { get; set; }
        public bool Active { get; set; }
    }

    public class PropagatePlanAdjustmentRequest
    {
        [Range(0, 999999.99)]
        public decimal NewPrice { get; set; }
        public int? NewDefaultSessionsCount { get; set; }
        public bool UpdatePendingPayments { get; set; } = true;
    }

    public class BulkMigratePlanRequest
    {
        [Required]
        public List<Guid> PatientPlanIds { get; set; } = new();
        [Required]
        public Guid TargetPlanId { get; set; }
        public bool UpdatePriceToTargetPlan { get; set; } = true;
    }
}
