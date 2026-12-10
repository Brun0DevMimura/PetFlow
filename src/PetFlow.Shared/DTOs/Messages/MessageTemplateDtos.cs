using System;
using PetFlow.Domain.Entities;

namespace PetFlow.Shared.DTOs.Messages
{
    public class MessageTemplateDto
    {
        public Guid Id { get; set; }
        public AppointmentStatus Status { get; set; }
        public string Content { get; set; } = string.Empty;
        public bool Active { get; set; }
    }

    public class UpdateMessageTemplateDto
    {
        public AppointmentStatus Status { get; set; }
        public string Content { get; set; } = string.Empty;
        public bool Active { get; set; }
    }
}
