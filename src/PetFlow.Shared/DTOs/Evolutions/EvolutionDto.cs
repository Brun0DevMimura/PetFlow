using System.ComponentModel.DataAnnotations;

namespace PetFlow.Shared.DTOs.Evolutions
{
    public class EvolutionDto
    {
        public Guid Id { get; set; }
        public Guid PatientId { get; set; }
        public DateTime Date { get; set; }
        public string Content { get; set; } = string.Empty;
        public string? PatientName { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class CreateEvolutionDto
    {
        [Required]
        public Guid PatientId { get; set; } 

        [Required(ErrorMessage = "A data é obrigatória.")]
        public DateTime Date { get; set; } = DateTime.UtcNow;

        [Required(ErrorMessage = "O conteúdo da evolução é obrigatório.")]
        [MinLength(3, ErrorMessage = "A evolução deve ter pelo menos 3 caracteres.")]
        public string Content { get; set; } = string.Empty;
    }

    public class UpdateEvolutionDto
    {
        [Required]
        public Guid Id { get; set; }

        [Required(ErrorMessage = "A data é obrigatória.")]
        public DateTime Date { get; set; }

        [Required(ErrorMessage = "O conteúdo da evolução é obrigatório.")]
        [MinLength(3, ErrorMessage = "A evolução deve ter pelo menos 3 caracteres.")]
        public string Content { get; set; } = string.Empty;
    }
}
