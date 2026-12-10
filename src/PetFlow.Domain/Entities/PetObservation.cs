using System.ComponentModel.DataAnnotations;

namespace PetFlow.Domain.Entities
{
    /// <summary>
    /// Evolução / observação cronológica do Pet por atendimento (suporta ditado por voz).
    /// </summary>
    public class PetObservation
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        public Guid PetId { get; set; }
        public virtual Pet Pet { get; set; } = null!;

        public Guid? PetAppointmentId { get; set; }
        public virtual PetAppointment? PetAppointment { get; set; }

        [MaxLength(450)]
        public string? AuthorUserId { get; set; }

        [MaxLength(150)]
        public string AuthorName { get; set; } = string.Empty;

        [Required]
        [MaxLength(4000)]
        public string Content { get; set; } = string.Empty;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }
}

