namespace PetFlow.Shared.DTOs.Schedule
{
    public class BlockedDateDto
    {
        public Guid Id { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string Description { get; set; } = string.Empty;
    }

    public class CreateBlockedDateDto
    {
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string Description { get; set; } = string.Empty;
    }
}
