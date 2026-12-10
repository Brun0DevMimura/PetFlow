using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Enums;

namespace PetFlow.Domain.Entities
{
    public class ServiceCatalog
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        [Required]
        [MaxLength(120)]
        public string Name { get; set; } = string.Empty; // Ex: Banho, Tosa Higiênica, Tosa na Tesoura, Hidratação

        [MaxLength(500)]
        public string? Description { get; set; }

        /// <summary>
        /// Porte aplicável. Null = preço único para todos os portes.
        /// </summary>
        public PetSize? ApplicableSize { get; set; }

        public int DefaultDurationMinutes { get; set; } = 60;
        public decimal BasePrice { get; set; }
        public bool IsActive { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}

