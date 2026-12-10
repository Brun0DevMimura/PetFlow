using PetFlow.Domain.Entities;

namespace PetFlow.Shared.DTOs.Anamnesis
{
    public class AnamnesisQuestionDto
    {
        public Guid Id { get; set; }
        public string Text { get; set; } = string.Empty;
        public QuestionType Type { get; set; }
        public bool IsRequired { get; set; }
        public int DisplayOrder { get; set; }
    }

    public class AnamnesisResponseDto
    {
        public Guid QuestionId { get; set; }
        public string QuestionText { get; set; } = string.Empty;
        public QuestionType QuestionType { get; set; }
        public bool IsRequired { get; set; }
        public string Answer { get; set; } = string.Empty;
    }

    public class PublicFormDto
    {
        public string ClinicName { get; set; } = string.Empty;
        public string? LogoUrl { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public List<AnamnesisQuestionDto> Questions { get; set; } = new();
    }

    public class SubmitAnamnesisDto
    {
        public string Token { get; set; } = string.Empty;
        public List<AnamnesisResponseDto> Responses { get; set; } = new();
    }
}
