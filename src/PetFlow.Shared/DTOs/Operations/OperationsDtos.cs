using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Entities;

namespace PetFlow.Shared.DTOs.Operations
{
    // CAD-05: Clínicas Terceiras / Parceiras
    public class PartnerClinicDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? Address { get; set; }
        public string? Notes { get; set; }
        public bool Active { get; set; } = true;
        public int LinkedPatientsCount { get; set; }
    }

    public class SavePartnerClinicDto
    {
        [Required(ErrorMessage = "O nome da clínica parceira é obrigatório.")]
        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;
        [MaxLength(20)]
        public string? Phone { get; set; }
        [MaxLength(250)]
        public string? Address { get; set; }
        [MaxLength(500)]
        public string? Notes { get; set; }
        public bool Active { get; set; } = true;
    }

    // CAD-06: Tipos de Atendimento / Serviços
    public class ServiceTypeDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public int DefaultDurationMinutes { get; set; } = 60;
        public decimal DefaultPrice { get; set; }
        public string ColorHex { get; set; } = "#1A7A8E";
        public bool IsHomeCareDefault { get; set; }
        public bool Active { get; set; } = true;
    }

    public class SaveServiceTypeDto
    {
        [Required(ErrorMessage = "O nome do serviço é obrigatório.")]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;
        [Range(10, 480)]
        public int DefaultDurationMinutes { get; set; } = 60;
        [Range(0, 100000)]
        public decimal DefaultPrice { get; set; }
        [MaxLength(20)]
        public string ColorHex { get; set; } = "#1A7A8E";
        public bool IsHomeCareDefault { get; set; }
        public bool Active { get; set; } = true;
    }

    // FIN-08 & APT-07: Configuração de Comissão e Cor do Profissional
    public class ProfessionalCommissionConfigDto
    {
        public string UserId { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? Nickname { get; set; }
        public string? Email { get; set; }
        public string Role { get; set; } = string.Empty;
        public CommissionType CommissionType { get; set; } = CommissionType.Percentage;
        public decimal CommissionValue { get; set; }
        public string AgendaColor { get; set; } = "#1A7A8E";
    }

    public class UpdateProfessionalCommissionDto
    {
        public CommissionType CommissionType { get; set; } = CommissionType.Percentage;
        [Range(0, 100000)]
        public decimal CommissionValue { get; set; }
        [MaxLength(20)]
        public string? AgendaColor { get; set; }
    }

    // FIN-09: Relatório de Atendimentos por Profissional & Fechamento de Comissões
    public class ProfessionalCommissionReportDto
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int TotalCompletedSessions { get; set; }
        public decimal TotalServiceRevenue { get; set; }
        public decimal TotalTravelCost { get; set; }
        public decimal TotalCommissionPayable { get; set; }
        public List<ProfessionalCommissionSummaryDto> Professionals { get; set; } = new();
        public List<ProfessionalSessionDetailDto> Sessions { get; set; } = new();
    }

    public class ProfessionalCommissionSummaryDto
    {
        public string ProfessionalId { get; set; } = string.Empty;
        public string ProfessionalName { get; set; } = string.Empty;
        public string AgendaColor { get; set; } = "#1A7A8E";
        public CommissionType CommissionType { get; set; }
        public decimal CommissionRuleValue { get; set; }
        public int CompletedSessions { get; set; }
        public int AbsentSessions { get; set; }
        public int ScheduledSessions { get; set; }
        public decimal TotalServiceValue { get; set; }
        public decimal TotalTravelCost { get; set; }
        public decimal TotalCommission { get; set; }
    }

    public class ProfessionalSessionDetailDto
    {
        public Guid AppointmentId { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string ProfessionalId { get; set; } = string.Empty;
        public string ProfessionalName { get; set; } = string.Empty;
        public string PatientName { get; set; } = string.Empty;
        public string? PartnerClinicName { get; set; }
        public string ServiceTypeName { get; set; } = "Atendimento";
        public AppointmentStatus Status { get; set; }
        public bool IsHomeCare { get; set; }
        public decimal ServicePrice { get; set; }
        public decimal TravelCost { get; set; }
        public decimal CommissionAmount { get; set; }
    }

    // APT-08: Estimativa de Distância & Custo de Deslocamento Home Care
    public class HomeCareDistanceRequestDto
    {
        public string? OriginAddress { get; set; }
        [Required]
        public string DestinationAddress { get; set; } = string.Empty;
        public decimal? CustomCostPerKm { get; set; }
        public decimal? CustomFixedFee { get; set; }
        public bool RoundTrip { get; set; } = true;
    }

    public class HomeCareDistanceResponseDto
    {
        public bool Success { get; set; }
        public string? Message { get; set; }
        public decimal? DistanceKm { get; set; }
        public decimal? EffectiveDistanceKm { get; set; }
        public decimal CostPerKmUsed { get; set; }
        public decimal FixedFeeUsed { get; set; }
        public decimal EstimatedTravelCost { get; set; }
        public string? GoogleMapsDirectionsUrl { get; set; }
        public string? WazeUrl { get; set; }
    }

    public class HomeCareSettingsDto
    {
        public decimal HomeCareCostPerKm { get; set; }
        public decimal HomeCareFixedFee { get; set; }
        public string? ClinicFullAddress { get; set; }
    }

    // SPRINT P1: Fechamento Clínico-Financeiro (Clínicas Parceiras + Famílias + Evoluções)
    public class ClinicalClosingReportDto
    {
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int TotalPatients { get; set; }
        public int TotalCompletedSessions { get; set; }
        public int TotalEvolutions { get; set; }
        public decimal TotalValue { get; set; }
        public List<PatientClosingSummaryDto> Patients { get; set; } = new();
    }

    public class PatientClosingSummaryDto
    {
        public Guid PatientId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string? PatientPhone { get; set; }
        public Guid? PartnerClinicId { get; set; }
        public string? PartnerClinicName { get; set; }
        public List<string> ProfessionalNames { get; set; } = new();
        public int CompletedSessionsCount { get; set; }
        public int AbsentSessionsCount { get; set; }
        public decimal TotalValue { get; set; }
        public List<PatientClosingSessionDto> Sessions { get; set; } = new();
        public List<PatientClosingEvolutionDto> Evolutions { get; set; } = new();
    }

    public class PatientClosingSessionDto
    {
        public Guid AppointmentId { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public string ProfessionalName { get; set; } = string.Empty;
        public string ServiceTypeName { get; set; } = "Atendimento";
        public AppointmentStatus Status { get; set; }
        public decimal ServicePrice { get; set; }
        public bool IsHomeCare { get; set; }
    }

    public class PatientClosingEvolutionDto
    {
        public Guid Id { get; set; }
        public DateTime Date { get; set; }
        public string Content { get; set; } = string.Empty;
    }
}
