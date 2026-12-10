using System;

namespace PetFlow.Shared.DTOs.Integrations
{
    public class GoogleCalendarEventDto
    {
        public string Id { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime? Start { get; set; }
        public DateTime? End { get; set; }
    }
}
