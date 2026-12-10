using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Enums;

namespace PetFlow.Domain.Entities
{
    public class PetAppointment
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        public Guid OwnerId { get; set; }
        public virtual Owner Owner { get; set; } = null!;

        public Guid PetId { get; set; }
        public virtual Pet Pet { get; set; } = null!;

        /// <summary>
        /// Profissional responsável (banhista / tosador).
        /// </summary>
        [MaxLength(450)]
        public string? ProfessionalId { get; set; }

        public DateTime Start { get; set; }
        public DateTime End { get; set; }

        public PetAppointmentStatus Status { get; set; } = PetAppointmentStatus.Scheduled;

        // Táxi Dog
        public bool UsesTaxiDog { get; set; } = false;
        public decimal TaxiDogFee { get; set; } = 0;

        public decimal TotalAmount { get; set; } = 0;

        /// <summary>
        /// Pertences deixados (guia, coleira, brinquedo) e estado inicial do pelo (nós, pulgas).
        /// </summary>
        [MaxLength(1000)]
        public string? CheckInNotes { get; set; }

        /// <summary>
        /// Pacote mensal vinculado para baixa automática de crédito ao concluir.
        /// </summary>
        public Guid? PetPlanSubscriptionId { get; set; }
        public virtual PetPlanSubscription? PetPlanSubscription { get; set; }
        public bool CreditDeducted { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public virtual ICollection<PetAppointmentItem> Items { get; set; } = new List<PetAppointmentItem>();
        public virtual ICollection<PetObservation> Observations { get; set; } = new List<PetObservation>();
    }

    public class PetAppointmentItem
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        public Guid PetAppointmentId { get; set; }
        public virtual PetAppointment PetAppointment { get; set; } = null!;

        public Guid ServiceCatalogId { get; set; }
        public virtual ServiceCatalog ServiceCatalog { get; set; } = null!;

        [Required]
        [MaxLength(120)]
        public string ServiceName { get; set; } = string.Empty;

        public decimal UnitPrice { get; set; }
        public int DurationMinutes { get; set; }
    }
}

