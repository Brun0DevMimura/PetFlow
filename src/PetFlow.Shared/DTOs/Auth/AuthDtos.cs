using System.ComponentModel.DataAnnotations;

namespace PetFlow.Shared.DTOs.Auth
{
    public class LoginRequest
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Password { get; set; } = string.Empty;
    }

    public class RegisterRequest
    {
        [Required]
        public string FullName { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [MinLength(6)]
        public string Password { get; set; } = string.Empty;

        [Compare(nameof(Password))]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class LoginResponse
    {
        public string Token { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public List<string> Roles { get; set; } = new();
    }

    public class ConfirmEmailRequest
    {
        public string UserId { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
    }

    public class ResendConfirmationEmailRequest
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;
    }

    public class ForgotPasswordRequest
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;
    }

    public class ResetPasswordRequest
    {
        [Required]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Token { get; set; } = string.Empty;

        [Required]
        [MinLength(6, ErrorMessage = "A senha deve ter no mínimo 6 caracteres.")]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[!@#$%]).{6,}$", 
            ErrorMessage = "A senha deve conter pelo menos uma letra maiúscula, uma minúscula, um número e um caractere especial (!@#$%).")]
        public string NewPassword { get; set; } = string.Empty;

        [Compare(nameof(NewPassword), ErrorMessage = "As senhas não conferem.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class TeamMemberDto
    {
        public string Id { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public bool EmailConfirmed { get; set; }
        public bool RestrictToOwnPatients { get; set; }
        public List<string> Roles { get; set; } = new();
        public List<string> AllowedModules { get; set; } = new();
    }

    public class UpdateTeamMemberPermissionsRequest
    {
        [Required]
        public string Role { get; set; } = "Professional";
        public bool RestrictToOwnPatients { get; set; }
        public string? PhoneNumber { get; set; }
        public List<string> AllowedModules { get; set; } = new();
    }

    public class TenantDto
    {
        public Guid Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Document { get; set; }
        public bool Active { get; set; }
        public int MaxUsers { get; set; }
        public string SubscriptionPlan { get; set; } = string.Empty;
        public string SubscriptionStatus { get; set; } = string.Empty;
        public DateTime? SubscriptionDueDate { get; set; }
        
        public decimal? CustomSubscriptionPrice { get; set; }
        public decimal DiscountPercentage { get; set; }
        public DateTime? DiscountUntil { get; set; }
        public DateTime? TrialStartDate { get; set; }
        public DateTime? TrialEndDate { get; set; }

        // Informações de Contato (ADM-15)
        public string? Phone { get; set; }
        public string? Email { get; set; }

        // Quarentena & Exclusão Segura (ADM-01)
        public bool IsInQuarantine { get; set; }
        public DateTime? QuarantineStartedAt { get; set; }
        public DateTime? ScheduledDeletionDate { get; set; }
        public string? QuarantineReason { get; set; }

        public DateTime CreatedAt { get; set; }

        // TH2-19: Indicadores operacionais no card do Estúdio (Painel Master)
        public int AppointmentsCount { get; set; }
        public int ActivePatientsCount { get; set; }
        public DateTime? LastActivityAt { get; set; }
    }

    public class QuarantineTenantRequest
    {
        public string? Reason { get; set; }
    }

    public class HardDeleteTenantRequest
    {
        public string Password { get; set; } = string.Empty;
        public string ConfirmationPhrase { get; set; } = string.Empty;
    }

    public class TeamQuotaDto
    {
        public int CurrentUsersCount { get; set; }
        public int MaxUsers { get; set; }
        public bool CanInvite { get; set; }
        public string SubscriptionPlan { get; set; } = string.Empty;
    }

    // Kit de Suporte Rápido & WhatsApp (ADM-10 & ADM-15)
    public class SupportResetLinkDto
    {
        public string UserId { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public string ResetLink { get; set; } = string.Empty;
        public string SuggestedWhatsAppMessage { get; set; } = string.Empty;
    }

    public class TenantSupportUserDto
    {
        public string Id { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string FullName { get; set; } = string.Empty;
        public string? PhoneNumber { get; set; }
        public bool EmailConfirmed { get; set; }
        public bool IsLockedOut { get; set; }
        public List<string> Roles { get; set; } = new();
    }
}

