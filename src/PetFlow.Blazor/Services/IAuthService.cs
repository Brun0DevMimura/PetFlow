using PetFlow.Shared.DTOs.Auth;

namespace PetFlow.Blazor.Services
{
    public interface IAuthService
    {
        Task<LoginResponse> Login(LoginRequest request);
        Task Register(RegisterRequest request);
        Task ConfirmEmail(ConfirmEmailRequest request);
        Task ResendConfirmationEmail(ResendConfirmationEmailRequest request);
        Task ForgotPassword(ForgotPasswordRequest request);
        Task ResetPassword(ResetPasswordRequest request);
        Task Logout();
        Task Invite(InviteRequest request);
        Task<List<TeamMemberDto>> GetTeam();
        Task<TeamQuotaDto?> GetTeamQuota();
        Task DeleteMember(string id);
        Task<string> ResendTeamMemberEmail(string id);
        Task<SupportResetLinkDto> SendTeamMemberPasswordReset(string id);
        Task<string> UpdateTeamMemberPermissions(string id, UpdateTeamMemberPermissionsRequest request);
        Task<List<TenantDto>> GetTenants();
        Task UpdateTenantSaaS(Guid id, TenantDto dto);
        Task<LoginResponse> ImpersonateTenant(Guid tenantId, string? tenantName = null);
        Task<bool> IsImpersonatingAsync();
        Task<string?> GetImpersonateTenantNameAsync();
        Task ExitImpersonateAsync();
        event Action? OnImpersonateStateChanged;

        // Kit de Suporte Rápido & WhatsApp (ADM-10 & ADM-15)
        Task<List<TenantSupportUserDto>> GetTenantSupportUsers(Guid tenantId);
        Task<SupportResetLinkDto> GenerateSupportResetLink(Guid tenantId, string? userId = null);
        Task ConfirmUserEmailManual(Guid tenantId, string userId);
        Task UnlockUserAccount(Guid tenantId, string userId);
        
        // Governança, Quarentena & Telemetria (ADM-01 & ADM-09)
        Task QuarantineTenant(Guid id, string? reason);
        Task UnquarantineTenant(Guid id);
        Task HardDeleteTenant(Guid id, string password, string confirmationPhrase);
        Task<PetFlow.Shared.DTOs.System.SystemHealthDto?> GetSystemHealthTelemetry();

        // Super Admin extensions (ADM-05 & ADM-08)
        Task<List<PetFlow.Domain.Entities.AuditLog>> GetAuditLogs(Guid? tenantId = null, DateTime? startDate = null, DateTime? endDate = null);
        Task<PetFlow.Shared.DTOs.Common.PagedResultDto<PetFlow.Domain.Entities.AuditLog>> GetAuditLogsPaged(PetFlow.Shared.DTOs.Audit.AuditLogFilterDto filter);
        Task<PetFlow.Shared.DTOs.Common.PagedResultDto<PetFlow.Shared.DTOs.Audit.SystemExceptionDto>> GetSystemExceptionsPaged(PetFlow.Shared.DTOs.Audit.SystemExceptionFilterDto filter);
        Task<PetFlow.Shared.DTOs.Audit.SystemExceptionSummaryDto?> GetSystemExceptionsSummary();
        Task ResolveSystemException(Guid id, string? notes = null);
        Task<int> CleanupExceptionsAsync(int days = 30);
        Task<int> CleanupLogsAsync(int days = 7);
        Task<List<PetFlow.Domain.Entities.SystemNotification>> GetAllNotifications();
        Task CreateNotification(PetFlow.Domain.Entities.SystemNotification notification);
        Task DeleteNotification(Guid id);
        Task ToggleNotification(Guid id);
        Task ForceLogoutAll();
        Task ForceLogoutTenant(Guid tenantId);
        Task<List<PetFlow.Domain.Entities.SystemNotification>> GetActiveNotifications();
        Task LogUiEventAsync(string action, string entity, string? entityId, string? description);

        // SaaS Billing & Métricas (ADM-04, ADM-06, ADM-12, SEC-06)
        Task<PetFlow.Shared.DTOs.SaaS.SaaSOverviewDto?> GetSaaSOverviewAsync();
        Task<List<PetFlow.Shared.DTOs.SaaS.StudioSaaSDetailDto>?> GetSaaSStudiosAsync();
        Task<bool> UpdateStudioBillingAsync(Guid tenantId, PetFlow.Shared.DTOs.SaaS.UpdateStudioBillingRequest request);
        Task<PetFlow.Shared.DTOs.SaaS.TenantBillingStatusDto?> GetTenantBillingStatusAsync();
    }
}
