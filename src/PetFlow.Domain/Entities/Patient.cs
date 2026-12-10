using System.ComponentModel.DataAnnotations;

namespace PetFlow.Domain.Entities
{
    public class Patient
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        [Required]
        [MaxLength(100)]
        public string FullName { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Nickname { get; set; }

        [EmailAddress]
        [MaxLength(100)]
        public string? Email { get; set; }

        [MaxLength(20)]
        public string Phone { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? EmergencyPhone { get; set; }

        [MaxLength(100)]
        public string? EmergencyContactName { get; set; }

        [MaxLength(20)]
        public string? LandlinePhone { get; set; }

        [MaxLength(14)]
        public string? CPF { get; set; }

        public DateTime? BirthDate { get; set; }

        [MaxLength(200)]
        public string? Address { get; set; }

        [MaxLength(20)]
        public string? Number { get; set; }

        [MaxLength(100)]
        public string? Complement { get; set; }

        [MaxLength(100)]
        public string? Neighborhood { get; set; }

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(100)]
        public string? State { get; set; }

        [MaxLength(2)]
        public string? UF { get; set; }

        [MaxLength(100)]
        public string? Country { get; set; }

        [MaxLength(20)]
        public string? ZipCode { get; set; }

        [MaxLength(20)]
        public string? RG { get; set; }

        [MaxLength(50)]
        public string? Gender { get; set; }

        [MaxLength(10)]
        public string? BloodType { get; set; }

        [MaxLength(1000)]
        public string? ClinicalHistory { get; set; }

        // Stores CID-10 codes as JSON: [{"code":"M54.5","description":"Dor lombar baixa"}]
        [MaxLength(2000)]
        public string? Cid10Codes { get; set; }

        public bool Active { get; set; } = true;

        public bool IsDeleted { get; set; } = false;
        public DateTime? DeletedAt { get; set; }
        [MaxLength(450)]
        public string? DeletedByUserId { get; set; }

        // CAD-05: Vínculo opcional a Clínica Terceira / Parceira
        public Guid? PartnerClinicId { get; set; }
        public virtual PartnerClinic? PartnerClinic { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public virtual ICollection<PatientPlan> PatientPlans { get; set; } = new List<PatientPlan>();
    }
}
