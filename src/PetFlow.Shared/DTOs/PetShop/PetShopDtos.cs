using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Enums;

namespace PetFlow.Shared.DTOs.PetShop
{
    // === OWNERS (TUTORES) ===
    public class OwnerDto
    {
        public Guid Id { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Document { get; set; }
        public string? ZipCode { get; set; }
        public string? Street { get; set; }
        public string? Number { get; set; }
        public string? Complement { get; set; }
        public string? Neighborhood { get; set; }
        public string? City { get; set; }
        public string? State { get; set; }
        public decimal? DistanceKm { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<PetSummaryDto> Pets { get; set; } = new();
    }

    public class SaveOwnerRequest
    {
        [Required(ErrorMessage = "Nome completo é obrigatório.")]
        [MaxLength(150)]
        public string FullName { get; set; } = string.Empty;

        [MaxLength(20)]
        public string? Phone { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(20)]
        public string? Document { get; set; }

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

        public decimal? DistanceKm { get; set; }

        [MaxLength(1000)]
        public string? Notes { get; set; }

        public bool IsActive { get; set; } = true;
    }

    // === PETS ===
    public class PetSummaryDto
    {
        public Guid Id { get; set; }
        public Guid OwnerId { get; set; }
        public string OwnerName { get; set; } = string.Empty;
        public string? OwnerPhone { get; set; }
        public string Name { get; set; } = string.Empty;
        public PetSpecies Species { get; set; }
        public Guid? BreedId { get; set; }
        public string? BreedName { get; set; }
        public PetSize Size { get; set; }
        public PetCoatType CoatType { get; set; }
        public decimal? WeightKg { get; set; }
        public DateTime? BirthDate { get; set; }
        public string? Temperament { get; set; }
        public string? AllergiesOrAlerts { get; set; }
        public string? PhotoUrl { get; set; }
        public bool IsActive { get; set; }
    }

    public class SavePetRequest
    {
        [Required]
        public Guid OwnerId { get; set; }

        [Required(ErrorMessage = "Nome do Pet é obrigatório.")]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        public PetSpecies Species { get; set; } = PetSpecies.Dog;
        public Guid? BreedId { get; set; }

        [MaxLength(100)]
        public string? CustomBreedName { get; set; }

        public PetSize Size { get; set; } = PetSize.M;
        public PetCoatType CoatType { get; set; } = PetCoatType.Short;
        public decimal? WeightKg { get; set; }
        public DateTime? BirthDate { get; set; }

        [MaxLength(100)]
        public string? Temperament { get; set; }

        [MaxLength(500)]
        public string? AllergiesOrAlerts { get; set; }

        [MaxLength(500)]
        public string? PhotoUrl { get; set; }

        public bool IsActive { get; set; } = true;
    }

    // === PET BREEDS ===
    public class PetBreedDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public PetSpecies Species { get; set; }
        public PetSize DefaultSize { get; set; }
        public PetCoatType DefaultCoatType { get; set; }
    }

    // === SERVICE CATALOG ===
    public class ServiceCatalogDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public PetSize? ApplicableSize { get; set; }
        public int DefaultDurationMinutes { get; set; }
        public decimal BasePrice { get; set; }
        public bool IsActive { get; set; }
    }

    public class SaveServiceCatalogRequest
    {
        [Required]
        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Description { get; set; }

        public PetSize? ApplicableSize { get; set; }

        [Range(5, 480)]
        public int DefaultDurationMinutes { get; set; } = 60;

        [Range(0, 100000)]
        public decimal BasePrice { get; set; }

        public bool IsActive { get; set; } = true;
    }

    // === PET APPOINTMENTS ===
    public class PetAppointmentDto
    {
        public Guid Id { get; set; }
        public Guid OwnerId { get; set; }
        public string OwnerName { get; set; } = string.Empty;
        public string? OwnerPhone { get; set; }
        public Guid PetId { get; set; }
        public string PetName { get; set; } = string.Empty;
        public PetSize PetSize { get; set; }
        public string? PetAlerts { get; set; }
        public string? ProfessionalId { get; set; }
        public DateTime Start { get; set; }
        public DateTime End { get; set; }
        public PetAppointmentStatus Status { get; set; }
        public bool UsesTaxiDog { get; set; }
        public decimal TaxiDogFee { get; set; }
        public decimal TotalAmount { get; set; }
        public string? CheckInNotes { get; set; }
        public Guid? PetPlanSubscriptionId { get; set; }
        public bool CreditDeducted { get; set; }
        public List<PetAppointmentItemDto> Items { get; set; } = new();
    }

    public class PetAppointmentItemDto
    {
        public Guid Id { get; set; }
        public Guid ServiceCatalogId { get; set; }
        public string ServiceName { get; set; } = string.Empty;
        public decimal UnitPrice { get; set; }
        public int DurationMinutes { get; set; }
    }

    public class CreatePetAppointmentRequest
    {
        [Required]
        public Guid OwnerId { get; set; }

        [Required]
        public Guid PetId { get; set; }

        public string? ProfessionalId { get; set; }

        [Required]
        public DateTime Start { get; set; }

        public bool UsesTaxiDog { get; set; }

        [MaxLength(1000)]
        public string? CheckInNotes { get; set; }

        public Guid? PetPlanSubscriptionId { get; set; }

        [Required]
        [MinLength(1, ErrorMessage = "Selecione ao menos um serviço.")]
        public List<Guid> ServiceCatalogIds { get; set; } = new();
    }

    public class UpdatePetAppointmentStatusRequest
    {
        [Required]
        public PetAppointmentStatus Status { get; set; }

        [MaxLength(1000)]
        public string? CheckInNotes { get; set; }
    }

    // === PET OBSERVATIONS ===
    public class PetObservationDto
    {
        public Guid Id { get; set; }
        public Guid PetId { get; set; }
        public Guid? PetAppointmentId { get; set; }
        public string AuthorName { get; set; } = string.Empty;
        public string Content { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class CreatePetObservationRequest
    {
        [Required]
        public Guid PetId { get; set; }

        public Guid? PetAppointmentId { get; set; }

        [Required(ErrorMessage = "Conteúdo da observação é obrigatório.")]
        [MaxLength(4000)]
        public string Content { get; set; } = string.Empty;
    }

    // === PET PLANS & SUBSCRIPTIONS ===
    public class PetPlanDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int IncludedCredits { get; set; }
        public int ValidityDays { get; set; }
        public PetSize? ApplicableSize { get; set; }
        public decimal Price { get; set; }
        public bool IsActive { get; set; }
    }

    public class SavePetPlanRequest
    {
        [Required]
        [MaxLength(120)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Description { get; set; }

        [Range(1, 100)]
        public int IncludedCredits { get; set; } = 4;

        [Range(1, 365)]
        public int ValidityDays { get; set; } = 30;

        public PetSize? ApplicableSize { get; set; }

        [Range(0, 100000)]
        public decimal Price { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class PetPlanSubscriptionDto
    {
        public Guid Id { get; set; }
        public Guid OwnerId { get; set; }
        public string OwnerName { get; set; } = string.Empty;
        public Guid PetId { get; set; }
        public string PetName { get; set; } = string.Empty;
        public Guid PetPlanId { get; set; }
        public string PlanName { get; set; } = string.Empty;
        public int TotalCredits { get; set; }
        public int UsedCredits { get; set; }
        public int RemainingCredits { get; set; }
        public DateTime StartDate { get; set; }
        public DateTime ExpirationDate { get; set; }
        public PetPlanStatus Status { get; set; }
    }

    public class CreatePetPlanSubscriptionRequest
    {
        [Required]
        public Guid OwnerId { get; set; }

        [Required]
        public Guid PetId { get; set; }

        [Required]
        public Guid PetPlanId { get; set; }
    }
}

