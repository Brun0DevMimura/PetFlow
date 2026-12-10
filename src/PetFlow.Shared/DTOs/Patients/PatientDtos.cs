using System.ComponentModel.DataAnnotations;

namespace PetFlow.Shared.DTOs.Patients
{
    public class PatientDto
    {
        public Guid Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string? Nickname { get; set; }
        public string? Email { get; set; }
        public string Phone { get; set; } = string.Empty;
        public string? CPF { get; set; }
        public DateTime? BirthDate { get; set; }
        public string? Address { get; set; }
        public string? Number { get; set; }
        public string? Complement { get; set; }
        public string? Neighborhood { get; set; }
        public string? City { get; set; }
        public string? State { get; set; }
        public string? UF { get; set; }
        public string? Country { get; set; }
        public string? ZipCode { get; set; }
        public string? EmergencyPhone { get; set; }
        public string? EmergencyContactName { get; set; }
        public string? LandlinePhone { get; set; }
        public string? RG { get; set; }
        public string? Gender { get; set; }
        public string? BloodType { get; set; }
        public string? ClinicalHistory { get; set; }
        public string? Cid10Codes { get; set; }
        public bool Active { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<string> ActivePlanNames { get; set; } = new();
        public DateTime? NextAppointment { get; set; }
        public PatientAttendanceSummaryDto? AttendanceSummary { get; set; }

        // CAD-05: Clínica Terceira / Parceira
        public Guid? PartnerClinicId { get; set; }
        public string? PartnerClinicName { get; set; }

        // TH2-10: Indicador de contrato assinado para filtros avançados
        public bool HasSignedContract { get; set; }
    }

    public class PatientAttendanceSummaryDto
    {
        public int TotalCompleted { get; set; }
        public int TotalAbsent { get; set; }
        public int TotalRescheduled { get; set; }
        public int TotalCanceled { get; set; }
        public int AttendanceRate { get; set; } // % de presença
    }

    public class CreatePatientDto
    {
        public string FullName { get; set; } = string.Empty;
        public string? Nickname { get; set; }
        public string? Email { get; set; }
        public string Phone { get; set; } = string.Empty;
        public string? CPF { get; set; }
        public DateTime? BirthDate { get; set; }
        public string? Address { get; set; }
        public string? Number { get; set; }
        public string? Complement { get; set; }
        public string? Neighborhood { get; set; }
        public string? City { get; set; }
        public string? State { get; set; }
        public string? UF { get; set; }
        public string? Country { get; set; }
        public string? ZipCode { get; set; }
        public string? EmergencyPhone { get; set; }
        public string? EmergencyContactName { get; set; }
        public string? LandlinePhone { get; set; }
        public string? RG { get; set; }
        public string? Gender { get; set; }
        public string? BloodType { get; set; }
        public string? ClinicalHistory { get; set; }
        public string? Cid10Codes { get; set; }
        public Guid? PartnerClinicId { get; set; }
    }

    public class UpdatePatientDto : CreatePatientDto
    {
        public Guid Id { get; set; }
        public bool Active { get; set; }
    }

    public class ImportPatientsResult
    {
        public int TotalProcessed { get; set; }
        public int SuccessCount { get; set; }
        public int ErrorCount { get; set; }
        public List<ImportError> Errors { get; set; } = new();
    }

    public class ImportError
    {
        public int LineNumber { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string PropertyName { get; set; } = string.Empty;
        public string ErrorMessage { get; set; } = string.Empty;
    }
}
