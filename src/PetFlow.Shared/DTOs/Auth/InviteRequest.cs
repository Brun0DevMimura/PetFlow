using System.ComponentModel.DataAnnotations;

namespace PetFlow.Shared.DTOs.Auth
{
    public class InviteRequest
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string FullName { get; set; } = string.Empty;

        [Required]
        public string Role { get; set; } = "Professional"; // "Professional" ou "Secretary"
    }
}
