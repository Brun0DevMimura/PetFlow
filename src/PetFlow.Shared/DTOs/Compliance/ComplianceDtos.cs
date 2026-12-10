using System.ComponentModel.DataAnnotations;

namespace PetFlow.Shared.DTOs.Compliance
{
    public class LgpdConsentDto
    {
        public Guid Id { get; set; }
        public Guid? PatientId { get; set; }
        public string? UserId { get; set; }
        public string SubjectName { get; set; } = string.Empty;
        public string TermVersion { get; set; } = "1.0";
        public DateTime AcceptedAt { get; set; }
        public string SignatureHash { get; set; } = string.Empty;
    }

    public class AcceptLgpdRequest
    {
        public Guid? PatientId { get; set; }
        public string? SubjectName { get; set; }
        public string TermVersion { get; set; } = "1.0";
    }

    public class PatientContractDto
    {
        public Guid Id { get; set; }
        public Guid PatientId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string ContractBody { get; set; } = string.Empty;
        public string SignatureDataUrl { get; set; } = string.Empty;
        public string SignerName { get; set; } = string.Empty;
        public string? SignerCpf { get; set; }
        public string DocumentHashSha256 { get; set; } = string.Empty;
        public string? SignedIp { get; set; }
        public string? SignedUserAgent { get; set; }
        public string? SignedDeviceInfo { get; set; }
        public double? SignedLatitude { get; set; }
        public double? SignedLongitude { get; set; }
        public string? LocationConsentStatus { get; set; }
        public string? TemplateKey { get; set; }
        public string Status { get; set; } = "Signed";
        public DateTime? ExpiresAt { get; set; }
        public DateTime SignedAt { get; set; }
    }

    public class SignContractRequest
    {
        public Guid? ExistingContractId { get; set; }
        [Required]
        public Guid PatientId { get; set; }
        [Required]
        public string Title { get; set; } = "Contrato de Prestação de Serviços de Pilates / Fisioterapia";
        [Required]
        public string ContractBody { get; set; } = string.Empty;
        [Required]
        public string SignatureDataUrl { get; set; } = string.Empty;
        [Required]
        public string SignerName { get; set; } = string.Empty;
        public string? SignerCpf { get; set; }
        public string? DeviceInfo { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public string? LocationConsentStatus { get; set; }
        public string? TemplateKey { get; set; }
        public int ExpirationDays { get; set; } = 7;
    }

    public class ContractTemplateDto
    {
        public Guid Id { get; set; }
        public string TemplateKey { get; set; } = "pilates";
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public int DefaultExpirationDays { get; set; } = 7;
        public DateTime UpdatedAt { get; set; }
    }

    public class SaveContractTemplateRequest
    {
        [Required]
        public string TemplateKey { get; set; } = "pilates";
        [Required]
        public string Title { get; set; } = string.Empty;
        [Required]
        public string Body { get; set; } = string.Empty;
        public int DefaultExpirationDays { get; set; } = 7;
    }

    public class CreatePublicContractLinkRequest
    {
        [Required]
        public Guid PatientId { get; set; }
        [Required]
        public string TemplateKey { get; set; } = "pilates";
        [Required]
        public string Title { get; set; } = string.Empty;
        [Required]
        public string Body { get; set; } = string.Empty;
        public int ExpirationDays { get; set; } = 7;
    }

    public class PublicContractLinkDto
    {
        public Guid ContractId { get; set; }
        public string PublicToken { get; set; } = string.Empty;
        public DateTime ExpiresAt { get; set; }
    }

    public class PublicContractViewDto
    {
        public string ClinicName { get; set; } = string.Empty;
        public string PatientName { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Body { get; set; } = string.Empty;
        public string Status { get; set; } = "Pending"; // Pending, Signed, Expired, Revoked
        public DateTime? ExpiresAt { get; set; }
        public DateTime? SignedAt { get; set; }
        public string? DocumentHashSha256 { get; set; }
    }

    public class SignPublicContractRequest
    {
        [Required]
        public string SignerName { get; set; } = string.Empty;
        [Required]
        public string SignerCpf { get; set; } = string.Empty;
        [Required]
        public string SignatureDataUrl { get; set; } = string.Empty;
        public string? DeviceInfo { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public string? LocationConsentStatus { get; set; } // Granted, Denied, Unavailable
    }

    public class RevokeContractRequest
    {
        [Required]
        [MaxLength(300)]
        public string Reason { get; set; } = string.Empty;
    }

    public class LgpdStatusDto
    {
        public bool HasAccepted { get; set; }
        public DateTime? AcceptedAt { get; set; }
        public string? TermVersion { get; set; }
    }

    public class BugReportDto
    {
        public Guid Id { get; set; }
        public Guid TenantId { get; set; }
        public string TenantName { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string? UserEmail { get; set; }
        public string? UserPhone { get; set; }
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Severity { get; set; } = "Medio";
        public int SeverityRank { get; set; } = 3;
        public string Status { get; set; } = "Aberto";
        public string? CurrentRoute { get; set; }
        public string? DeviceInfo { get; set; }
        public string? ResolutionNotes { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ResolvedAt { get; set; }
    }

    public class CreateBugReportRequest
    {
        [Required]
        public string Title { get; set; } = string.Empty;
        [Required]
        public string Description { get; set; } = string.Empty;
        public string Severity { get; set; } = "Medio"; // Critico, Alto, Medio, Baixo
        public string? CurrentRoute { get; set; }
        public string? DeviceInfo { get; set; }
    }

    public class UpdateBugReportStatusRequest
    {
        [Required]
        public string Status { get; set; } = "EmAnalise";
        public string? ResolutionNotes { get; set; }
    }

    public class Patient360TimelineItemDto
    {
        public DateTime Timestamp { get; set; }
        public string Category { get; set; } = string.Empty; // Appointment, Evolution, Anamnesis, Payment, Contract, LGPD, Audit
        public string Action { get; set; } = string.Empty;
        public string Title { get; set; } = string.Empty;
        public string Details { get; set; } = string.Empty;
        public string? PerformedBy { get; set; }
    }

    public class Patient360Dto
    {
        public Guid PatientId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public string? Email { get; set; }
        public bool HasLgpdConsent { get; set; }
        public int TotalAppointments { get; set; }
        public int TotalEvolutions { get; set; }
        public int TotalPayments { get; set; }
        public int TotalContracts { get; set; }
        public List<Patient360TimelineItemDto> Timeline { get; set; } = new();
    }

    public class StudioEventDto
    {
        public Guid Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime EventDate { get; set; }
        public string? Location { get; set; }
        public decimal Price { get; set; }
        public int MaxCapacity { get; set; }
        public bool Active { get; set; }
        public int EnrolledCount { get; set; }
        public List<EventRegistrationDto> Registrations { get; set; } = new();
    }

    public class EventRegistrationDto
    {
        public Guid Id { get; set; }
        public Guid StudioEventId { get; set; }
        public Guid? PatientId { get; set; }
        public string ParticipantName { get; set; } = string.Empty;
        public string? ParticipantPhone { get; set; }
        public string? ParticipantEmail { get; set; }
        public bool Paid { get; set; }
        public bool Attended { get; set; }
        public DateTime RegisteredAt { get; set; }
    }

    public class CreateStudioEventRequest
    {
        [Required]
        public string Title { get; set; } = string.Empty;
        public string? Description { get; set; }
        public DateTime EventDate { get; set; } = DateTime.Today.AddDays(7).AddHours(9);
        public string? Location { get; set; }
        public decimal Price { get; set; }
        public int MaxCapacity { get; set; } = 20;
    }

    public class RegisterEventParticipantRequest
    {
        public Guid? PatientId { get; set; }
        [Required]
        public string ParticipantName { get; set; } = string.Empty;
        public string? ParticipantPhone { get; set; }
        public string? ParticipantEmail { get; set; }
        public bool Paid { get; set; } = false;
    }
}
