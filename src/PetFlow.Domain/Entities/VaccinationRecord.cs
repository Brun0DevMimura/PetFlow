using System.ComponentModel.DataAnnotations;

namespace PetFlow.Domain.Entities
{
    /// <summary>
    /// Carteira de vacinas do Pet (estrutura pronta no banco para Fase 2 pós-MVP).
    /// </summary>
    public class VaccinationRecord
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        public Guid PetId { get; set; }
        public virtual Pet Pet { get; set; } = null!;

        [Required]
        [MaxLength(120)]
        public string VaccineName { get; set; } = string.Empty;

        public DateTime AppliedDate { get; set; }
        public DateTime? NextDueDate { get; set; }

        [MaxLength(120)]
        public string? VeterinarianName { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}

