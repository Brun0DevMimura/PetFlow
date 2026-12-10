using System;
using System.IdentityModel.Tokens.Jwt;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;

namespace PetFlow.Api.Middleware
{
    public class TokenValidationMiddleware
    {
        private readonly RequestDelegate _next;

        public TokenValidationMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (context.User.Identity?.IsAuthenticated == true)
            {
                var userId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                var iat = context.User.FindFirst(JwtRegisteredClaimNames.Iat)?.Value;

                if (!string.IsNullOrEmpty(userId) && !string.IsNullOrEmpty(iat))
                {
                    using var scope = context.RequestServices.CreateScope();
                    var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
                    var user = await userManager.FindByIdAsync(userId);

                    if (user != null && user.ForceLogoutBefore.HasValue)
                    {
                        var iatSeconds = long.Parse(iat);
                        var logoutBeforeSeconds = new DateTimeOffset(user.ForceLogoutBefore.Value, TimeSpan.Zero).ToUnixTimeSeconds();

                        if (iatSeconds < logoutBeforeSeconds)
                        {
                            context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                            await context.Response.WriteAsJsonAsync(new { Message = "Sua sessão foi expirada pelo sistema. Por favor, faça login novamente." });
                            return;
                        }
                    }
                }
            }

            await _next(context);
        }
    }
}
