namespace PetFlow.Application.Interfaces
{
    public interface ICurrentUserService
    {
        string? UserId { get; }
        string? UserFullName { get; }
        Guid TenantId { get; }
        bool IsSuperAdmin { get; }
        string? Role => null;
        bool IsImpersonating { get; }
        string? ImpersonatedUserId { get; }
        string? ImpersonatedUserName { get; }
        string? ImpersonatedUserEmail { get; }
    }
}
