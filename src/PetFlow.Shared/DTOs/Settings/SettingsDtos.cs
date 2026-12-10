using System.ComponentModel.DataAnnotations;
using PetFlow.Domain.Enums;

namespace PetFlow.Shared.DTOs.Settings
{
    public class AppearanceSettingsDto
    {
        public string PrimaryColor { get; set; } = "#3B82F6";
        public string SecondaryColor { get; set; } = "#64748B";
        public string AppTitle { get; set; } = "PetFlow";
        public string? LogoUrl { get; set; }
        public BusinessType BusinessType { get; set; } = BusinessType.Health;
    }

    public class ClinicSettingsDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Document { get; set; } // CNPJ/CPF
        public string? Phone { get; set; }
        public string? Email { get; set; }
        
        // Address
        public string? ZipCode { get; set; }
        public string? Street { get; set; }
        public string? Number { get; set; }
        public string? Complement { get; set; }
        public string? Neighborhood { get; set; }
        public string? City { get; set; }
        public string? State { get; set; }
        public string? GoogleMapsUrl { get; set; }
        public string? GoogleReviewUrl { get; set; }
        public string TimeZoneId { get; set; } = "America/Sao_Paulo";
    }

    public class UserProfileDto
    {
        public string FullName { get; set; } = string.Empty;
        public string? Nickname { get; set; }
        public string? Email { get; set; }
    }

    public class ChangePasswordDto
    {
        [Required]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required]
        [MinLength(6)]
        public string NewPassword { get; set; } = string.Empty;

        [Required]
        [Compare("NewPassword")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
