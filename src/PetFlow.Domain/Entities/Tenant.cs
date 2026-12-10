using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Enums;

namespace PetFlow.Domain.Entities
{
    public class Tenant
    {
        public Guid Id { get; set; } = Guid.NewGuid();

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? Document { get; set; } // CNPJ ou CPF

        public string? LogoUrl { get; set; }
        public string? PrimaryColor { get; set; }
        public string? SecondaryColor { get; set; }
        public string? AppTitle { get; set; }
        public BusinessType BusinessType { get; set; } = BusinessType.Health;
        
        // Contact Info
        [MaxLength(20)]
        public string? Phone { get; set; }
        
        [MaxLength(100)]
        public string? Email { get; set; }

        // Address
        [MaxLength(10)]
        public string? ZipCode { get; set; }
        
        [MaxLength(150)]
        public string? Street { get; set; }
        
        [MaxLength(20)]
        public string? Number { get; set; }
        
        [MaxLength(100)]
        public string? Complement { get; set; }
        
        [MaxLength(100)]
        public string? Neighborhood { get; set; }
        
        [MaxLength(100)]
        public string? City { get; set; }
        
        [MaxLength(2)]
        public string? State { get; set; }

        public string? GoogleMapsUrl { get; set; }
        public string? GoogleReviewUrl { get; set; }

        [MaxLength(50)]
        public string TimeZoneId { get; set; } = "America/Sao_Paulo";

        public bool Active { get; set; } = true;

        // SaaS Subscription Control
        public int MaxUsers { get; set; } = 3; 
        public string SubscriptionPlan { get; set; } = "Trial"; 
        public string SubscriptionStatus { get; set; } = "Active"; 
        public DateTime? SubscriptionDueDate { get; set; }
        
        // Customization & Discounts
        public decimal? CustomSubscriptionPrice { get; set; }
        public decimal DiscountPercentage { get; set; } = 0;
        public DateTime? DiscountUntil { get; set; }
        public DateTime? TrialStartDate { get; set; }
        public DateTime? TrialEndDate { get; set; }
        
        // Quarentena & Exclusão Segura em 2 Passos (ADM-01)
        public bool IsInQuarantine { get; set; } = false;
        public DateTime? QuarantineStartedAt { get; set; }
        public DateTime? ScheduledDeletionDate { get; set; }
        public string? QuarantineReason { get; set; }

        // Asaas Integration
        public string? AsaasCustomerId { get; set; }

        // APT-08: Configurações padrão de deslocamento Home Care
        public decimal HomeCareCostPerKm { get; set; } = 0;
        public decimal HomeCareFixedFee { get; set; } = 0;

        // AI-04: Governança e Limite Mensal de Créditos de IA (null = padrão do plano)
        public int? MonthlyAiCreditsLimit { get; set; }
        public bool IsAiEnabled { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

        // Relacionamento com usuários (opcional aqui, dependendo da estratégia de Identity)
        public virtual ICollection<ApplicationUser> Users { get; set; } = new List<ApplicationUser>();
    }
}
