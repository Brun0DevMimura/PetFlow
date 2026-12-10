using System.ComponentModel.DataAnnotations;

namespace PetFlow.Domain.Entities
{
    /// <summary>
    /// SEC-04: Registro auditável de aceite do Termo de Privacidade e Consentimento LGPD.
    /// </summary>
    public class LgpdConsent
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }
        public Guid? PatientId { get; set; }
        public string? UserId { get; set; }

        [Required]
        [MaxLength(150)]
        public string SubjectName { get; set; } = string.Empty;

        [Required]
        [MaxLength(30)]
        public string TermVersion { get; set; } = "1.0";

        public DateTime AcceptedAt { get; set; } = DateTime.UtcNow;

        [MaxLength(64)]
        public string? IpAddress { get; set; }

        [MaxLength(128)]
        public string SignatureHash { get; set; } = string.Empty;
    }

    /// <summary>
    /// CTR-01: Contrato de prestação de serviços assinado eletronicamente com hash SHA-256 e timestamp.
    /// </summary>
    public class PatientContract
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }
        public Guid PatientId { get; set; }
        public Patient? Patient { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string ContractBody { get; set; } = string.Empty;

        [Required]
        public string SignatureDataUrl { get; set; } = string.Empty;

        [Required]
        [MaxLength(150)]
        public string SignerName { get; set; } = string.Empty;

        [MaxLength(128)]
        public string DocumentHashSha256 { get; set; } = string.Empty;

        [MaxLength(64)]
        public string? SignedIp { get; set; }

        // P5 / TH2-20: Trilha completa de evidências jurídicas & ciclo de vida
        [MaxLength(20)]
        public string? SignerCpf { get; set; }

        [MaxLength(500)]
        public string? SignedUserAgent { get; set; }

        [MaxLength(200)]
        public string? SignedDeviceInfo { get; set; }

        public double? SignedLatitude { get; set; }
        public double? SignedLongitude { get; set; }

        [MaxLength(40)]
        public string? LocationConsentStatus { get; set; } // Granted, Denied, Unavailable

        [MaxLength(40)]
        public string? TemplateKey { get; set; }

        [MaxLength(24)]
        public string Status { get; set; } = "Signed"; // Signed, Pending, Expired, Revoked

        [MaxLength(64)]
        public string? PublicToken { get; set; }

        public DateTime? RevokedAt { get; set; }

        [MaxLength(300)]
        public string? RevocationReason { get; set; }

        public DateTime? ExpiresAt { get; set; }
        public DateTime SignedAt { get; set; } = DateTime.UtcNow;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// P5 / TH2-20: Modelos de contrato editáveis e salváveis por estúdio (até 4 modelos).
    /// </summary>
    public class ContractTemplate
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        [Required]
        [MaxLength(40)]
        public string TemplateKey { get; set; } = "pilates"; // pilates, fisio, homecare, services

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        public string Body { get; set; } = string.Empty;

        public int DefaultExpirationDays { get; set; } = 7;
        public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// P6 / TH2-24: Reporte de problemas / chamados técnicos com classificação de gravidade e fila exclusiva no Painel Master.
    /// </summary>
    public class BugReport
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        [MaxLength(160)]
        public string TenantName { get; set; } = string.Empty;

        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        [MaxLength(150)]
        public string UserName { get; set; } = string.Empty;

        [MaxLength(160)]
        public string? UserEmail { get; set; }

        [MaxLength(40)]
        public string? UserPhone { get; set; }

        [Required]
        [MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Required]
        [MaxLength(3000)]
        public string Description { get; set; } = string.Empty;

        [Required]
        [MaxLength(24)]
        public string Severity { get; set; } = "Medio"; // Critico, Alto, Medio, Baixo

        public int SeverityRank { get; set; } = 3; // 1=Critico, 2=Alto, 3=Medio, 4=Baixo

        [Required]
        [MaxLength(24)]
        public string Status { get; set; } = "Aberto"; // Aberto, EmAnalise, Resolvido

        [MaxLength(250)]
        public string? CurrentRoute { get; set; }

        [MaxLength(300)]
        public string? DeviceInfo { get; set; }

        [MaxLength(1000)]
        public string? ResolutionNotes { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public DateTime? ResolvedAt { get; set; }
    }

    /// <summary>
    /// EVT-01: Eventos, Cursos & Workshops pontuais do estúdio.
    /// </summary>
    public class StudioEvent
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        [Required]
        [MaxLength(160)]
        public string Title { get; set; } = string.Empty;

        [MaxLength(1000)]
        public string? Description { get; set; }

        public DateTime EventDate { get; set; }

        [MaxLength(200)]
        public string? Location { get; set; }

        public decimal Price { get; set; }
        public int MaxCapacity { get; set; } = 20;
        public bool Active { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        public virtual ICollection<EventRegistration> Registrations { get; set; } = new List<EventRegistration>();
    }

    public class EventRegistration
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }
        public Guid StudioEventId { get; set; }
        public StudioEvent? StudioEvent { get; set; }

        public Guid? PatientId { get; set; }
        public Patient? Patient { get; set; }

        [Required]
        [MaxLength(150)]
        public string ParticipantName { get; set; } = string.Empty;

        [MaxLength(25)]
        public string? ParticipantPhone { get; set; }

        [MaxLength(150)]
        public string? ParticipantEmail { get; set; }

        public bool Paid { get; set; } = false;
        public bool Attended { get; set; } = false;
        public DateTime RegisteredAt { get; set; } = DateTime.UtcNow;
    }
}
