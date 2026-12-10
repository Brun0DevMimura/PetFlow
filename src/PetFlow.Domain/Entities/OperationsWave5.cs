using System.ComponentModel.DataAnnotations;

namespace PetFlow.Domain.Entities
{
    /// <summary>
    /// CAD-05: Clínica Terceira / Parceira vinculável a pacientes.
    /// </summary>
    public class PartnerClinic
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        [Required]
        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? Phone { get; set; }

        [MaxLength(250)]
        public string? Address { get; set; }

        [MaxLength(500)]
        public string? Notes { get; set; }

        public bool Active { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// CAD-06: Catálogo de Tipos de Atendimento / Serviços da Clínica (Fisioterapia, Pilates, Domicílio, etc.).
    /// </summary>
    public class ServiceType
    {
        public Guid Id { get; set; } = Guid.NewGuid();
        public Guid TenantId { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public int DefaultDurationMinutes { get; set; } = 60;
        public decimal DefaultPrice { get; set; } = 0;

        [MaxLength(20)]
        public string ColorHex { get; set; } = "#1A7A8E";

        public bool IsHomeCareDefault { get; set; } = false;
        public bool Active { get; set; } = true;
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    }

    /// <summary>
    /// FIN-08: Modalidade de cálculo de comissão do profissional.
    /// </summary>
    public enum CommissionType
    {
        Percentage = 0,
        FixedPerSession = 1
    }
}
