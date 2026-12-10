using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Enums;

namespace PetFlow.Domain.Entities
{
    public class Pet
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        public Guid OwnerId { get; set; }
        public virtual Owner Owner { get; set; } = null!;

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public PetSpecies Species { get; set; } = PetSpecies.Dog;

        public Guid? BreedId { get; set; }
        public virtual PetBreed? Breed { get; set; }

        [MaxLength(100)]
        public string? CustomBreedName { get; set; }

        public PetSize Size { get; set; } = PetSize.M;
        public PetCoatType CoatType { get; set; } = PetCoatType.Short;

        public decimal? WeightKg { get; set; }
        public DateTime? BirthDate { get; set; }

        [MaxLength(100)]
        public string? Temperament { get; set; } // Ex: Dócil, Agitado, Bravo com secador

        [MaxLength(500)]
        public string? AllergiesOrAlerts { get; set; } // Ex: Alergia a shampoo com perfume, otite

        [MaxLength(500)]
        public string? PhotoUrl { get; set; }

        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public virtual ICollection<PetAppointment> Appointments { get; set; } = new List<PetAppointment>();
        public virtual ICollection<PetObservation> Observations { get; set; } = new List<PetObservation>();
        public virtual ICollection<PetPlanSubscription> PlanSubscriptions { get; set; } = new List<PetPlanSubscription>();
        public virtual ICollection<VaccinationRecord> Vaccinations { get; set; } = new List<VaccinationRecord>();
    }
}

