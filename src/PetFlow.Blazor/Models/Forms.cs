using PetFlow.Shared.DTOs.Schedule;
using PetFlow.Shared.DTOs.Appointments;

namespace PetFlow.Blazor.Models
{
    public class BlockScheduleForm
    {
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string Description { get; set; } = string.Empty;
        
        // Recurrence
        public bool IsRecurrent { get; set; }
        public DateTime? RecurrenceEnd { get; set; }
        public List<DayOfWeek> SelectedDays { get; set; } = new();

        public CreateBlockedDateDto ToDto()
        {
            return new CreateBlockedDateDto
            {
                Start = Start,
                End = End,
                Description = Description
            };
        }
    }

    public class AppointmentForm
    {
        public Guid PatientId { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string? Notes { get; set; }

        public bool IsRecurrent { get; set; }
        public DateTime? RecurrenceEnd { get; set; }
        public List<DayOfWeek> SelectedDays { get; set; } = new();
        public string? ProfessionalId { get; set; }

        // Onda 5: CAD-06 & APT-08
        public Guid? ServiceTypeId { get; set; }
        public decimal? ServicePrice { get; set; }
        public bool IsHomeCare { get; set; }
        public string? HomeCareAddress { get; set; }
        public decimal? HomeCareDistanceKm { get; set; }
        public decimal? HomeCareTravelCost { get; set; }

        public CreateAppointmentDto ToDto()
        {
            return new CreateAppointmentDto
            {
                 PatientId = PatientId,
                 Start = Start,
                 End = End,
                 Notes = Notes,
                 ProfessionalId = ProfessionalId,
                 ServiceTypeId = ServiceTypeId,
                 ServicePrice = ServicePrice,
                 IsHomeCare = IsHomeCare,
                 HomeCareAddress = HomeCareAddress,
                 HomeCareDistanceKm = HomeCareDistanceKm,
                 HomeCareTravelCost = HomeCareTravelCost
            };
        }
    }
    public class DeleteAppointmentArgs
    {
        public Guid Id { get; set; }
        public string? Scope { get; set; }
    }

    public class AppointmentMovedArgs
    {
        public AppointmentDto Appointment { get; set; } = null!;
        public DateTime NewStart { get; set; }
        public DateTime NewEnd { get; set; }
    }
}
