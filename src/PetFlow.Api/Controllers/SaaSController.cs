using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;
using PetFlow.Shared.Constants;
using PetFlow.Shared.DTOs.SaaS;

namespace PetFlow.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class SaaSController : ControllerBase
    {
        private readonly PetFlowDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ICurrentUserService _currentUserService;
        private readonly IAuditLogService _auditLogService;
        private readonly IConfiguration _configuration;

        public SaaSController(
            PetFlowDbContext context,
            UserManager<ApplicationUser> userManager,
            ICurrentUserService currentUserService,
            IAuditLogService auditLogService,
            IConfiguration configuration)
        {
            _context = context;
            _userManager = userManager;
            _currentUserService = currentUserService;
            _auditLogService = auditLogService;
            _configuration = configuration;
        }

        /// <summary>
        /// ADM-04, ADM-06: Retorna visão executiva do SaaS com MRR, ARR, churn radar e funil de onboarding.
        /// </summary>
        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("overview")]
        public async Task<ActionResult<SaaSOverviewDto>> GetOverview()
        {
            var now = DateTime.UtcNow;
            var sevenDaysAgo = now.AddDays(-7);

            var tenants = await _context.Tenants
                .IgnoreQueryFilters()
                .AsNoTracking()
                .ToListAsync();

            var userCountsByTenant = await _userManager.Users
                .AsNoTracking()
                .Where(u => u.TenantId != null)
                .GroupBy(u => u.TenantId!.Value)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count);

            var appointments7Days = await _context.Appointments
                .IgnoreQueryFilters()
                .Where(a => a.Start >= sevenDaysAgo)
                .GroupBy(a => a.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count);

            var totalAppointments = await _context.Appointments
                .IgnoreQueryFilters()
                .GroupBy(a => a.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count);

            var totalPatients = await _context.Patients
                .IgnoreQueryFilters()
                .Where(p => !p.IsDeleted)
                .GroupBy(p => p.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count);

            var overview = new SaaSOverviewDto
            {
                TotalStudios = tenants.Count,
                ActiveStudios = tenants.Count(t => t.Active && !t.IsInQuarantine),
                QuarantineStudios = tenants.Count(t => t.IsInQuarantine),
            };

            decimal totalMrr = 0;
            int paidStudiosCount = 0;
            int churnRiskCount = 0;
            int upsellOpportunityCount = 0;
            int overdueCount = 0;
            int graceCount = 0;
            int trialCount = 0;

            var planStats = new Dictionary<string, (int StudiosCount, decimal Revenue)>(StringComparer.OrdinalIgnoreCase);

            foreach (var t in tenants)
            {
                var plan = NormalizePlanName(t.SubscriptionPlan);
                bool isFreeOrTrial = IsFreeOrTrialPlan(plan);
                if (isFreeOrTrial)
                {
                    trialCount++;
                }

                decimal price = CalculateEffectivePrice(t, plan, now);

                // Status de Vencimento e Carência
                if (t.SubscriptionDueDate.HasValue && t.SubscriptionDueDate.Value < now)
                {
                    var daysOverdue = (now - t.SubscriptionDueDate.Value).TotalDays;
                    if (daysOverdue <= SubscriptionPlans.DefaultGracePeriodDays)
                    {
                        graceCount++;
                    }
                    else
                    {
                        overdueCount++;
                    }
                }

                if (t.Active && !t.IsInQuarantine && price > 0)
                {
                    totalMrr += price;
                    paidStudiosCount++;
                }

                // Agrupamento por plano
                if (!planStats.ContainsKey(plan))
                    planStats[plan] = (0, 0);

                var cur = planStats[plan];
                planStats[plan] = (cur.StudiosCount + 1, cur.Revenue + (t.Active && !t.IsInQuarantine ? price : 0));

                // Usuários da clínica (consulta via dicionário agrupado no SQL)
                userCountsByTenant.TryGetValue(t.Id, out int studioUsers);
                var maxUsers = t.MaxUsers > 0 ? t.MaxUsers : SubscriptionPlans.GetDefaultMaxUsers(plan);

                if (studioUsers >= (maxUsers * 0.8))
                {
                    upsellOpportunityCount++;
                }

                // Churn Risk: Estúdio ativo sem agendamentos nos últimos 7 dias (desde que criado há mais de 10 dias)
                appointments7Days.TryGetValue(t.Id, out int recentApts);

                if (t.Active && !t.IsInQuarantine && (now - t.CreatedAt).TotalDays > 10 && recentApts == 0)
                {
                    churnRiskCount++;
                }
            }

            overview.MonthlyRecurringRevenue = totalMrr;
            overview.AnnualRecurringRevenue = totalMrr * 12;
            overview.AverageTicket = paidStudiosCount > 0 ? Math.Round(totalMrr / paidStudiosCount, 2) : 0;
            overview.OverdueStudios = overdueCount;
            overview.GracePeriodStudios = graceCount;
            overview.TrialStudios = trialCount;
            overview.ChurnRiskCount = churnRiskCount;
            overview.UpsellOpportunityCount = upsellOpportunityCount;

            overview.PlanDistribution = planStats.Select(p => new SaaSPlanDistributionDto
            {
                PlanName = p.Key,
                StudiosCount = p.Value.StudiosCount,
                MonthlyRevenue = p.Value.Revenue,
                PercentageOfTotal = tenants.Count > 0 ? Math.Round((double)p.Value.StudiosCount / tenants.Count * 100, 1) : 0
            }).OrderByDescending(p => p.MonthlyRevenue).ToList();

            // Funil de Onboarding
            int withTeam = tenants.Count(t => userCountsByTenant.TryGetValue(t.Id, out var c) && c > 1);
            int withPatients = tenants.Count(t => totalPatients.TryGetValue(t.Id, out var p) && p > 0);
            int withAppointments = tenants.Count(t => totalAppointments.TryGetValue(t.Id, out var a) && a > 0);
            int fullyOnboarded = tenants.Count(t =>
                userCountsByTenant.TryGetValue(t.Id, out var c) && c > 1 &&
                totalPatients.TryGetValue(t.Id, out var p) && p > 0 &&
                totalAppointments.TryGetValue(t.Id, out var a) && a > 0
            );

            overview.OnboardingFunnel = new SaaSOnboardingFunnelDto
            {
                TotalStudios = tenants.Count,
                WithTeam = withTeam,
                WithPatients = withPatients,
                WithAppointments = withAppointments,
                FullyOnboarded = fullyOnboarded,
                OnboardingRatePercentage = tenants.Count > 0 ? Math.Round((double)fullyOnboarded / tenants.Count * 100, 1) : 0
            };

            return Ok(overview);
        }

        /// <summary>
        /// ADM-04, ADM-06, ADM-12: Lista todos os estúdios com detalhes completos de SaaS, métricas de churn, adoção e cota.
        /// </summary>
        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("studios")]
        public async Task<ActionResult<List<StudioSaaSDetailDto>>> GetStudiosDetails()
        {
            var studios = await BuildStudiosDetailsListAsync();
            return Ok(studios);
        }

        /// <summary>
        /// ADM-04: Atualiza os dados de faturamento, plano e limites de um estúdio.
        /// </summary>
        [Authorize(Roles = "SuperAdmin")]
        [HttpPut("studios/{tenantId}/billing")]
        public async Task<IActionResult> UpdateStudioBilling(Guid tenantId, [FromBody] UpdateStudioBillingRequest request)
        {
            var tenant = await _context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == tenantId);
            if (tenant == null)
                return NotFound("Estúdio não encontrado.");

            tenant.SubscriptionPlan = request.SubscriptionPlan;
            tenant.SubscriptionStatus = request.SubscriptionStatus;
            tenant.SubscriptionDueDate = request.SubscriptionDueDate;
            tenant.CustomSubscriptionPrice = request.CustomSubscriptionPrice;
            tenant.DiscountPercentage = request.DiscountPercentage;
            tenant.DiscountUntil = request.DiscountUntil;

            if (request.MaxUsers > 0)
            {
                tenant.MaxUsers = request.MaxUsers;
            }

            await _context.SaveChangesAsync();

            await _auditLogService.LogSecurityActionAsync(
                "UpdateSaaSBilling",
                tenantId.ToString(),
                $"SuperAdmin alterou billing do estúdio '{tenant.Name}': Plano={request.SubscriptionPlan}, Status={request.SubscriptionStatus}, MaxUsers={tenant.MaxUsers}, Vencimento={request.SubscriptionDueDate:yyyy-MM-dd}");

            return Ok(new { Message = "Faturamento do estúdio atualizado com sucesso!" });
        }

        /// <summary>
        /// ADM-13: Exportação Gerencial Completa da base de estúdios e uso em CSV.
        /// </summary>
        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("export-csv")]
        public async Task<IActionResult> ExportStudiosCsv()
        {
            var studios = await BuildStudiosDetailsListAsync();

            var sb = new StringBuilder();

            // UTF-8 BOM
            sb.Append('\uFEFF');

            // Header CSV com separador ponto-e-vírgula (padrão Excel Brasil)
            sb.AppendLine("Nome do Estúdio;Documento;Telefone;E-mail;Segmento;Plano;Status;Vencimento;Preço Mensal (R$);Desconto (%);Cota Max Usuários;Usuários Ativos;% Uso Cota;Total Pacientes;Total Agendamentos;Agendamentos 7d;Agenda;Financeiro;Anamnese;Evoluções;Saúde da Conta;Carência;Bloqueado;Quarentena;Data de Criação");

            foreach (var s in studios)
            {
                var dueDateStr = s.SubscriptionDueDate.HasValue ? s.SubscriptionDueDate.Value.ToString("dd/MM/yyyy") : "-";
                var createdStr = s.CreatedAt.ToString("dd/MM/yyyy HH:mm");
                var priceStr = s.EffectivePrice.ToString("F2");
                var discountStr = s.DiscountPercentage.ToString("F0");

                sb.AppendLine(
                    $"\"{EscapeCsv(s.TenantName)}\";" +
                    $"\"{EscapeCsv(s.Document ?? "")}\";" +
                    $"\"{EscapeCsv(s.Phone ?? "")}\";" +
                    $"\"{EscapeCsv(s.Email ?? "")}\";" +
                    $"\"{EscapeCsv(s.BusinessType)}\";" +
                    $"\"{EscapeCsv(s.SubscriptionPlan)}\";" +
                    $"\"{EscapeCsv(s.SubscriptionStatus)}\";" +
                    $"\"{dueDateStr}\";" +
                    $"\"{priceStr}\";" +
                    $"\"{discountStr}\";" +
                    $"{s.MaxUsers};" +
                    $"{s.CurrentUsersCount};" +
                    $"{s.QuotaUsagePercentage}%;" +
                    $"{s.TotalPatientsCount};" +
                    $"{s.TotalAppointmentsCount};" +
                    $"{s.RecentAppointmentsCount7Days};" +
                    $"\"{(s.HasAgenda ? "Sim" : "Não")}\";" +
                    $"\"{(s.HasFinancial ? "Sim" : "Não")}\";" +
                    $"\"{(s.HasAnamnese ? "Sim" : "Não")}\";" +
                    $"\"{(s.HasEvolution ? "Sim" : "Não")}\";" +
                    $"\"{EscapeCsv(s.HealthStatus)}\";" +
                    $"\"{(s.IsInGracePeriod ? $"Sim ({s.GraceDaysRemaining}d)" : "Não")}\";" +
                    $"\"{(s.IsPaywallBlocked ? "Sim" : "Não")}\";" +
                    $"\"{(s.IsInQuarantine ? "Sim" : "Não")}\";" +
                    $"\"{createdStr}\""
                );
            }

            var bytes = Encoding.UTF8.GetBytes(sb.ToString());
            var fileName = $"PetFlow_SaaS_Export_{DateTime.UtcNow:yyyyMMdd_HHmm}.csv";

            return File(bytes, "text/csv; charset=utf-8", fileName);
        }

        /// <summary>
        /// SEC-06: Consulta o status de faturamento e Paywall do estúdio logado no momento.
        /// </summary>
        [HttpGet("tenant-billing-status")]
        public async Task<ActionResult<TenantBillingStatusDto>> GetCurrentTenantBillingStatus()
        {
            var tenantId = _currentUserService.TenantId;
            if (tenantId == Guid.Empty)
            {
                // SuperAdmin ou usuário sem tenant
                return Ok(new TenantBillingStatusDto
                {
                    TenantId = Guid.Empty,
                    TenantName = "PetFlow Global",
                    SubscriptionPlan = "Root",
                    SubscriptionStatus = "Active",
                    IsInGracePeriod = false,
                    IsBlocked = false
                });
            }

            var tenant = await _context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == tenantId);
            if (tenant == null)
                return NotFound("Estúdio não encontrado.");

            var now = DateTime.UtcNow;
            bool isInGrace = false;
            int graceRemaining = 0;
            bool isBlocked = false;
            string? blockReason = null;

            if (tenant.IsInQuarantine)
            {
                isBlocked = true;
                blockReason = "Estúdio pausado ou em quarentena administrativa. Entre em contato com o suporte.";
            }
            else if (!tenant.Active)
            {
                isBlocked = true;
                blockReason = "Estúdio desativado. Entre em contato com o suporte para reativação.";
            }
            else if (tenant.SubscriptionDueDate.HasValue && tenant.SubscriptionDueDate.Value < now)
            {
                var daysOverdue = (now - tenant.SubscriptionDueDate.Value).TotalDays;
                if (daysOverdue <= SubscriptionPlans.DefaultGracePeriodDays)
                {
                    isInGrace = true;
                    graceRemaining = Math.Max(1, SubscriptionPlans.DefaultGracePeriodDays - (int)Math.Floor(daysOverdue));
                }
                else
                {
                    isBlocked = true;
                    blockReason = $"Sua assinatura do plano {tenant.SubscriptionPlan} venceu em {tenant.SubscriptionDueDate.Value:dd/MM/yyyy} e ultrapassou a carência de 3 dias.";
                }
            }

            var plan = NormalizePlanName(tenant.SubscriptionPlan);
            var price = CalculateEffectivePrice(tenant, plan, now);
            var supportPhone = _configuration["SaaS:SupportWhatsAppNumber"] ?? "5511999999999";
            var msg = Uri.EscapeDataString($"Olá equipe PetFlow! Gostaria de regularizar o pagamento da assinatura do plano {plan} para o estúdio {tenant.Name}. Podem me enviar a chave Pix?");

            return Ok(new TenantBillingStatusDto
            {
                TenantId = tenant.Id,
                TenantName = tenant.Name,
                SubscriptionPlan = plan,
                SubscriptionStatus = tenant.SubscriptionStatus ?? "Active",
                SubscriptionDueDate = tenant.SubscriptionDueDate,
                IsInGracePeriod = isInGrace,
                GraceDaysRemaining = graceRemaining,
                IsBlocked = isBlocked,
                BlockReason = blockReason,
                EffectivePrice = price,
                SupportWhatsAppUrl = $"https://wa.me/{supportPhone}?text={msg}"
            });
        }

        private async Task<List<StudioSaaSDetailDto>> BuildStudiosDetailsListAsync()
        {
            var now = DateTime.UtcNow;
            var sevenDaysAgo = now.AddDays(-7);

            var tenants = await _context.Tenants
                .IgnoreQueryFilters()
                .AsNoTracking()
                .OrderBy(t => t.Name)
                .ToListAsync();

            var userCountsByTenant = await _userManager.Users
                .AsNoTracking()
                .Where(u => u.TenantId != null)
                .GroupBy(u => u.TenantId!.Value)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count);

            var totalPatients = await _context.Patients
                .IgnoreQueryFilters()
                .Where(p => !p.IsDeleted)
                .GroupBy(p => p.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count);

            var appointmentStats = await _context.Appointments
                .IgnoreQueryFilters()
                .GroupBy(a => a.TenantId)
                .Select(g => new
                {
                    TenantId = g.Key,
                    TotalCount = g.Count(),
                    RecentCount = g.Count(a => a.Start >= sevenDaysAgo),
                    LastDate = g.Max(a => (DateTime?)a.Start)
                })
                .ToDictionaryAsync(x => x.TenantId, x => x);

            // Módulos adotados (ADM-12)
            var tenantsWithFinancial = await _context.Payments
                .IgnoreQueryFilters()
                .Select(p => p.TenantId)
                .Distinct()
                .Union(_context.PatientPlans.IgnoreQueryFilters().Select(pp => pp.TenantId).Distinct())
                .ToHashSetAsync();

            var tenantsWithAnamnese = await _context.AnamnesisResponses
                .IgnoreQueryFilters()
                .Select(a => a.TenantId)
                .Distinct()
                .ToHashSetAsync();

            var tenantsWithEvolution = await _context.Evolutions
                .IgnoreQueryFilters()
                .Select(e => e.TenantId)
                .Distinct()
                .ToHashSetAsync();

            var result = new List<StudioSaaSDetailDto>(tenants.Count);

            foreach (var t in tenants)
            {
                var plan = NormalizePlanName(t.SubscriptionPlan);
                decimal price = CalculateEffectivePrice(t, plan, now);

                // Usuários e cota
                userCountsByTenant.TryGetValue(t.Id, out int studioUsersCount);
                var maxUsers = t.MaxUsers > 0 ? t.MaxUsers : SubscriptionPlans.GetDefaultMaxUsers(plan);
                int quotaUsage = maxUsers > 0 ? (int)Math.Min(100, Math.Round((double)studioUsersCount / maxUsers * 100)) : 0;
                bool isQuotaNearOrFull = studioUsersCount >= (maxUsers * 0.8);

                // Atividade
                totalPatients.TryGetValue(t.Id, out int patientsCount);
                int totalApts = 0;
                int recentApts = 0;
                DateTime? lastAptDate = null;

                if (appointmentStats.TryGetValue(t.Id, out var aptStat))
                {
                    totalApts = aptStat.TotalCount;
                    recentApts = aptStat.RecentCount;
                    lastAptDate = aptStat.LastDate;
                }

                // Vencimento e Carência (SEC-06)
                bool isInGrace = false;
                int graceRemaining = 0;
                bool isBlocked = false;
                int daysUntilDue = 0;

                if (t.SubscriptionDueDate.HasValue)
                {
                    var diffDays = (t.SubscriptionDueDate.Value - now).TotalDays;
                    daysUntilDue = (int)Math.Round(diffDays);

                    if (diffDays < 0)
                    {
                        var overdueDays = Math.Abs(diffDays);
                        if (overdueDays <= SubscriptionPlans.DefaultGracePeriodDays)
                        {
                            isInGrace = true;
                            graceRemaining = Math.Max(1, SubscriptionPlans.DefaultGracePeriodDays - (int)Math.Floor(overdueDays));
                        }
                        else
                        {
                            isBlocked = true;
                        }
                    }
                }

                // Saúde & Churn (ADM-06)
                string healthStatus = "Saudável";
                if (t.IsInQuarantine)
                {
                    healthStatus = "Quarentena";
                }
                else if (isBlocked)
                {
                    healthStatus = "Bloqueado";
                }
                else if (isInGrace)
                {
                    healthStatus = "Carência";
                }
                else if (totalApts > 0 && recentApts == 0 && (now - t.CreatedAt).TotalDays > 14)
                {
                    healthStatus = "Risco de Churn";
                }
                else if (totalApts == 0 && (now - t.CreatedAt).TotalDays > 7)
                {
                    healthStatus = "Atenção";
                }

                result.Add(new StudioSaaSDetailDto
                {
                    TenantId = t.Id,
                    TenantName = t.Name,
                    Document = t.Document,
                    Phone = t.Phone,
                    Email = t.Email,
                    BusinessType = t.BusinessType.ToString(),
                    SubscriptionPlan = plan,
                    SubscriptionStatus = t.SubscriptionStatus ?? "Active",
                    SubscriptionDueDate = t.SubscriptionDueDate,
                    EffectivePrice = price,
                    CustomSubscriptionPrice = t.CustomSubscriptionPrice,
                    DiscountPercentage = t.DiscountPercentage,
                    DiscountUntil = t.DiscountUntil,
                    TrialEndDate = t.TrialEndDate,
                    MaxUsers = maxUsers,
                    CurrentUsersCount = studioUsersCount,
                    QuotaUsagePercentage = quotaUsage,
                    IsQuotaNearOrFull = isQuotaNearOrFull,
                    TotalPatientsCount = patientsCount,
                    TotalAppointmentsCount = totalApts,
                    RecentAppointmentsCount7Days = recentApts,
                    TotalInstructorsCount = studioUsersCount,
                    LastAppointmentDate = lastAptDate,
                    CreatedAt = t.CreatedAt,
                    HasAgenda = totalApts > 0,
                    HasFinancial = tenantsWithFinancial.Contains(t.Id),
                    HasAnamnese = tenantsWithAnamnese.Contains(t.Id),
                    HasEvolution = tenantsWithEvolution.Contains(t.Id),
                    HealthStatus = healthStatus,
                    IsInGracePeriod = isInGrace,
                    GraceDaysRemaining = graceRemaining,
                    IsPaywallBlocked = isBlocked,
                    DaysUntilDueOrOverdue = daysUntilDue,
                    IsInQuarantine = t.IsInQuarantine,
                    ScheduledDeletionDate = t.ScheduledDeletionDate
                });
            }

            return result;
        }

        private static string NormalizePlanName(string? subscriptionPlan)
        {
            return string.IsNullOrWhiteSpace(subscriptionPlan) ? SubscriptionPlans.Trial : subscriptionPlan.Trim();
        }

        private static bool IsFreeOrTrialPlan(string plan)
        {
            return plan.Equals(SubscriptionPlans.Free, StringComparison.OrdinalIgnoreCase) ||
                   plan.Equals(SubscriptionPlans.Trial, StringComparison.OrdinalIgnoreCase);
        }

        private static decimal CalculateEffectivePrice(Tenant t, string plan, DateTime now)
        {
            if (IsFreeOrTrialPlan(plan))
            {
                return 0m;
            }

            var price = t.CustomSubscriptionPrice ?? SubscriptionPlans.GetDefaultPrice(plan);
            if (t.DiscountPercentage > 0 && (t.DiscountUntil == null || t.DiscountUntil > now))
            {
                var discount = price * (t.DiscountPercentage / 100m);
                price = Math.Max(0m, price - discount);
            }

            return price;
        }

        /// <summary>
        /// Sanitiza valores para exportação CSV prevenindo CSV Formula Injection (=, +, -, @, Tab, CR)
        /// e escapando aspas duplas conforme RFC 4180.
        /// </summary>
        private static string EscapeCsv(string val)
        {
            if (string.IsNullOrEmpty(val)) return string.Empty;

            var sanitized = val.TrimStart();
            if (sanitized.Length > 0 && (sanitized[0] == '=' || sanitized[0] == '+' || sanitized[0] == '-' || sanitized[0] == '@' || val[0] == '\t' || val[0] == '\r'))
            {
                val = "'" + val;
            }

            return val.Replace("\"", "\"\"");
        }
    }
}
