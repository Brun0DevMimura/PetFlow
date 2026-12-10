namespace PetFlow.Domain.Entities
{
    public class Appointment
    {
        public Guid Id { get; set; }
        public Guid TenantId { get; set; }
        public Guid PatientId { get; set; }
        public Patient Patient { get; set; } = null!;
        public string? ProfessionalId { get; set; } // ID do Profissional responsável (ApplicationUser)
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public AppointmentStatus Status { get; set; }
        public string? Notes { get; set; }
        public string? ExternalEventId { get; set; }
        
        // Recurrence fields
        public Guid? RecurrenceGroupId { get; set; } // Groups instances of the same recurring series
        
        // Reschedule tracking
        public DateTime? OriginalStart { get; set; }
        public DateTime? RescheduledAt { get; set; }
        public int RescheduledCount { get; set; } = 0;
        public string? RescheduleReason { get; set; }
        public bool IsRescheduled => RescheduledCount > 0;

        // APT-06 / APT-08: Atendimento Domiciliar / Home Care Pro
        public bool IsHomeCare { get; set; } = false;
        public string? HomeCareAddress { get; set; }
        public decimal? HomeCareDistanceKm { get; set; }
        public decimal? HomeCareTravelCost { get; set; }

        // CAD-06: Tipo de Atendimento / Serviço e Valor
        public Guid? ServiceTypeId { get; set; }
        public virtual ServiceType? ServiceType { get; set; }
        public decimal? ServicePrice { get; set; }

        // FIN-08: Comissão calculada/congelada do profissional neste atendimento
        public decimal? CommissionAmount { get; set; }
        
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    public enum AppointmentStatus
    {
        Scheduled = 0,
        AwaitingConfirmation = 1,
        Confirmed = 2,
        Canceled = 3,
        Completed = 4,
        Absent = 5,
        Incomplete = 6,
        /// <summary>
        /// Reagendamento agora é controlado automaticamente por RescheduledCount. Mantido apenas para compatibilidade de dados legados.
        /// </summary>
        Rescheduled = 7
    }
}
