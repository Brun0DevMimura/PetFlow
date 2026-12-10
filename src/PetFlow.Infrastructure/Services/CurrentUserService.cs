using Microsoft.AspNetCore.Http;
using PetFlow.Application.Interfaces;
using System.Security.Claims;
using System;

namespace PetFlow.Infrastructure.Services
{
    public class CurrentUserService : ICurrentUserService
    {
        private readonly IHttpContextAccessor _httpContextAccessor;

        public CurrentUserService(IHttpContextAccessor httpContextAccessor)
        {
            _httpContextAccessor = httpContextAccessor;
        }

        public string? UserId => _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);

        public string? UserFullName => _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Name) ?? _httpContextAccessor.HttpContext?.User?.FindFirstValue("unique_name");

        public Guid TenantId
        {
            get
            {
                var tenantClaim = _httpContextAccessor.HttpContext?.User?.FindFirstValue("tenant_id");
                return Guid.TryParse(tenantClaim, out var tenantId) ? tenantId : Guid.Empty;
            }
        }

        public bool IsSuperAdmin => 
            _httpContextAccessor.HttpContext?.User?.IsInRole("SuperAdmin") == true ||
            _httpContextAccessor.HttpContext?.User?.HasClaim(c => 
                (c.Type == ClaimTypes.Role || c.Type == "role" || c.Type == "roles" || c.Type.EndsWith("/role")) &&
                string.Equals(c.Value, "SuperAdmin", StringComparison.OrdinalIgnoreCase)) == true;

        public string? Role =>
            _httpContextAccessor.HttpContext?.User?.FindFirstValue(ClaimTypes.Role)
            ?? _httpContextAccessor.HttpContext?.User?.FindFirstValue("role");

        public bool IsImpersonating => string.Equals(
            _httpContextAccessor.HttpContext?.User?.FindFirstValue("is_impersonating"),
            "True",
            StringComparison.OrdinalIgnoreCase);

        public string? ImpersonatedUserId => _httpContextAccessor.HttpContext?.User?.FindFirstValue("impersonated_user_id");

        public string? ImpersonatedUserName => _httpContextAccessor.HttpContext?.User?.FindFirstValue("impersonated_user_name");

        public string? ImpersonatedUserEmail => _httpContextAccessor.HttpContext?.User?.FindFirstValue("impersonated_user_email");
    }
}
