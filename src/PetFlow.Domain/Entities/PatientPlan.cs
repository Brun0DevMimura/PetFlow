using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace PetFlow.Domain.Entities
{
    public class PatientPlan
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        public Guid TenantId { get; set; }

        [Required]
        public Guid PatientId { get; set; }
        public Patient? Patient { get; set; }

        [Required]
        public Guid PlanId { get; set; }
        public Plan? Plan { get; set; }

        public DateTime StartDate { get; set; } = DateTime.UtcNow;
        public DateTime? EndDate { get; set; }

        public decimal Price { get; set; }
        public int? TotalSessions { get; set; }
        public int UsedSessions { get; set; } = 0;
        public int? PaymentDay { get; set; }

        public bool Active { get; set; } = true;
    }
}
