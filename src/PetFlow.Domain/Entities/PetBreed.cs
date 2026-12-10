using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Enums;

namespace PetFlow.Domain.Entities
{
    /// <summary>
    /// Tabela global de raças PT-BR (sem TenantId), seedada automaticamente.
    /// </summary>
    public class PetBreed
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public PetSpecies Species { get; set; } = PetSpecies.Dog;
        public PetSize DefaultSize { get; set; } = PetSize.M;
        public PetCoatType DefaultCoatType { get; set; } = PetCoatType.Short;
    }
}

