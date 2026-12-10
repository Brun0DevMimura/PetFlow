using System;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using PetFlow.Infrastructure.Data;
using PetFlow.Shared.Constants;

namespace PetFlow.Api.Middleware
{
    /// <summary>
    /// SEC-06: Middleware de Defesa em Profundidade para o SaaS Paywall e Quarentena.
    /// Intercepta chamadas autenticadas à API para estúdios em quarentena, inativos ou com assinatura vencida
    /// além do período de carência (Grace Period de 3 dias), impedindo bypass via DevTools ou chamadas diretas.
    /// </summary>
    public class SaaSPaywallMiddleware
    {
        private readonly RequestDelegate _next;

        public SaaSPaywallMiddleware(RequestDelegate next)
        {
            _next = next;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            if (context.User.Identity?.IsAuthenticated == true &&
                !context.User.IsInRole("SuperAdmin") &&
                !context.User.IsInRole("SupportAdmin"))
            {
                var path = context.Request.Path.Value ?? string.Empty;

                // Permitir endpoints essenciais de autenticação, status do paywall e diagnóstico
                if (!path.StartsWith("/api/auth", StringComparison.OrdinalIgnoreCase) &&
                    !path.StartsWith("/api/saas/tenant-billing-status", StringComparison.OrdinalIgnoreCase) &&
                    !path.StartsWith("/api/test", StringComparison.OrdinalIgnoreCase))
                {
                    var tenantClaim = context.User.FindFirst("tenant_id")?.Value;
                    if (Guid.TryParse(tenantClaim, out var tenantId) && tenantId != Guid.Empty)
                    {
                        using var scope = context.RequestServices.CreateScope();
                        var dbContext = scope.ServiceProvider.GetRequiredService<PetFlowDbContext>();

                        var tenant = await dbContext.Tenants
                            .IgnoreQueryFilters()
                            .AsNoTracking()
                            .FirstOrDefaultAsync(t => t.Id == tenantId);

                        if (tenant != null)
                        {
                            var now = DateTime.UtcNow;
                            bool isPaywallBlocked = false;
                            string blockMessage = string.Empty;

                            if (tenant.IsInQuarantine)
                            {
                                isPaywallBlocked = true;
                                blockMessage = "Acesso suspenso: Estúdio em quarentena administrativa.";
                            }
                            else if (!tenant.Active)
                            {
                                isPaywallBlocked = true;
                                blockMessage = "Acesso suspenso: Estúdio inativo.";
                            }
                            else if (tenant.SubscriptionDueDate.HasValue && tenant.SubscriptionDueDate.Value < now)
                            {
                                var overdueDays = (now - tenant.SubscriptionDueDate.Value).TotalDays;
                                if (overdueDays > SubscriptionPlans.DefaultGracePeriodDays)
                                {
                                    isPaywallBlocked = true;
                                    blockMessage = $"Assinatura suspensa (Paywall): Fatura vencida em {tenant.SubscriptionDueDate.Value:dd/MM/yyyy} além da carência de {SubscriptionPlans.DefaultGracePeriodDays} dias.";
                                }
                            }

                            if (isPaywallBlocked)
                            {
                                context.Response.StatusCode = StatusCodes.Status402PaymentRequired;
                                await context.Response.WriteAsJsonAsync(new
                                {
                                    StatusCode = StatusCodes.Status402PaymentRequired,
                                    Error = "PaymentRequired",
                                    Message = blockMessage
                                });
                                return;
                            }
                        }
                    }
                }
            }

            await _next(context);
        }
    }
}

