using System.ComponentModel.DataAnnotations;

namespace PetFlow.Domain.Entities
{
    public class Owner
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        [Required]
        [MaxLength(150)]
        public string FullName { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? Phone { get; set; } // WhatsApp principal

        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(20)]
        public string? Document { get; set; } // CPF

        [MaxLength(10)]
        public string? ZipCode { get; set; }

        [MaxLength(150)]
        public string? Street { get; set; }

        [MaxLength(20)]
        public string? Number { get; set; }

        [MaxLength(100)]
        public string? Complement { get; set; }

        [MaxLength(100)]
        public string? Neighborhood { get; set; }

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(2)]
        public string? State { get; set; }

        /// <summary>
        /// Distância em km para cálculo automático de Táxi Dog.
        /// </summary>
        public decimal? DistanceKm { get; set; }

        [MaxLength(1000)]
        public string? Notes { get; set; }

        public bool IsActive { get; set; } = true;
        public bool IsDeleted { get; set; } = false;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public virtual ICollection<Pet> Pets { get; set; } = new List<Pet>();
        public virtual ICollection<PetAppointment> Appointments { get; set; } = new List<PetAppointment>();
        public virtual ICollection<PetPlanSubscription> PlanSubscriptions { get; set; } = new List<PetPlanSubscription>();
    }
}

