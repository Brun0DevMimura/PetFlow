using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Entities;

namespace PetFlow.Shared.DTOs.Appointments
{
    public class AppointmentDto
    {
        public Guid Id { get; set; }
        public Guid PatientId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string? PatientPhone { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public AppointmentStatus Status { get; set; }
        public string? Notes { get; set; }
        public string? ExternalEventId { get; set; }
        public bool IsGoogleEvent { get; set; }
        public string? ProfessionalId { get; set; }
        public string? ProfessionalName { get; set; }
        
        // Recurrence fields
        public Guid? RecurrenceGroupId { get; set; }
        public bool IsRecurring => RecurrenceGroupId.HasValue;

        // Reschedule fields
        public DateTime? OriginalStart { get; set; }
        public DateTime? RescheduledAt { get; set; }
        public int RescheduledCount { get; set; }
        public string? RescheduleReason { get; set; }
        public bool IsRescheduled => RescheduledCount > 0;

        // For UI display
        public int? UsedSessions { get; set; }
        public int? TotalSessions { get; set; }

        // APT-06 / APT-08: Atendimento Domiciliar / Home Care Pro
        public bool IsHomeCare { get; set; }
        public string? HomeCareAddress { get; set; }
        public decimal? HomeCareDistanceKm { get; set; }
        public decimal? HomeCareTravelCost { get; set; }

        // CAD-06: Tipo de Serviço & Valor
        public Guid? ServiceTypeId { get; set; }
        public string? ServiceTypeName { get; set; }
        public string? ServiceTypeColor { get; set; }
        public decimal? ServicePrice { get; set; }

        // FIN-08: Comissão do Profissional
        public decimal? CommissionAmount { get; set; }
    }

    public class CreateAppointmentDto
    {
        [Required]
        public Guid PatientId { get; set; }

        [Required]
        public DateTime Start { get; set; }

        [Required]
        public DateTime End { get; set; }

        public string? Notes { get; set; }
        public string? ExternalEventId { get; set; }
        public string? ProfessionalId { get; set; }
        
        // For recurring series grouping
        public Guid? RecurrenceGroupId { get; set; }

        // APT-06 / APT-08: Home Care Pro
        public bool IsHomeCare { get; set; }
        public string? HomeCareAddress { get; set; }
        public decimal? HomeCareDistanceKm { get; set; }
        public decimal? HomeCareTravelCost { get; set; }

        // CAD-06: Tipo de Serviço & Valor
        public Guid? ServiceTypeId { get; set; }
        public decimal? ServicePrice { get; set; }
    }

    public class UpdateAppointmentDto
    {
        public Guid Id { get; set; }
        public Guid PatientId { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public AppointmentStatus Status { get; set; }
        public string? Notes { get; set; }
        public string? ExternalEventId { get; set; }
        public string? PatientName { get; set; }
        public string? ProfessionalId { get; set; }
        
        // For recurring appointments
        public Guid? RecurrenceGroupId { get; set; }
        public string? EditScope { get; set; } // "THIS" or "ALL"

        // Reschedule fields
        public DateTime? OriginalStart { get; set; }
        public DateTime? RescheduledAt { get; set; }
        public int RescheduledCount { get; set; }
        public string? RescheduleReason { get; set; }
        public bool IsInternalAdjustment { get; set; } = false;

        // For UI display
        public int? UsedSessions { get; set; }
        public int? TotalSessions { get; set; }

        // APT-06 / APT-08: Atendimento Domiciliar / Home Care Pro
        public bool IsHomeCare { get; set; }
        public string? HomeCareAddress { get; set; }
        public decimal? HomeCareDistanceKm { get; set; }
        public decimal? HomeCareTravelCost { get; set; }

        // CAD-06: Tipo de Serviço & Valor
        public Guid? ServiceTypeId { get; set; }
        public string? ServiceTypeName { get; set; }
        public string? ServiceTypeColor { get; set; }
        public decimal? ServicePrice { get; set; }

        // FIN-08: Comissão do Profissional
        public decimal? CommissionAmount { get; set; }
    }
}
