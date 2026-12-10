using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Dashboard;
using PetFlow.Shared.Utils;

namespace PetFlow.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class DashboardController : ControllerBase
    {
        private readonly IDashboardService _dashboardService;
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;

        public DashboardController(IDashboardService dashboardService, IPetFlowDbContext context, ICurrentUserService currentUserService)
        {
            _dashboardService = dashboardService;
            _context = context;
            _currentUserService = currentUserService;
        }

        private async Task<string> GetTenantTimeZoneIdAsync(CancellationToken ct)
        {
            if (_currentUserService != null && _currentUserService.TenantId != Guid.Empty)
            {
                var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == _currentUserService.TenantId, ct);
                if (!string.IsNullOrWhiteSpace(tenant?.TimeZoneId))
                {
                    return tenant.TimeZoneId;
                }
            }
            return TimeZoneHelper.DefaultTimeZoneId;
        }

        [HttpGet("summary")]
        public async Task<ActionResult<DashboardSummaryDto>> GetSummary([FromQuery] string? professionalId, CancellationToken ct)
        {
            var effectiveProfessionalId = professionalId;
            var isRestricted = string.Equals(User.FindFirst("restrict_own_patients")?.Value, "true", StringComparison.OrdinalIgnoreCase);
            var isAdminOrSecretary = User.IsInRole("Admin") || User.IsInRole("SuperAdmin") || User.IsInRole("Secretary");
            if (isRestricted && !isAdminOrSecretary)
            {
                effectiveProfessionalId = _currentUserService.UserId;
            }

            var includeFinance = PetFlow.Shared.Constants.StudioModules.HasAccess(User, PetFlow.Shared.Constants.StudioModules.Finance);
            var summary = await _dashboardService.GetSummaryAsync(effectiveProfessionalId, includeFinance, ct);
            return Ok(summary);
        }

        /// <summary>
        /// TH2-16: Séries gráficas mensais (12 meses) e anuais (5 anos) para Atendimentos e Cancelamentos, com filtro por profissional e isolamento P1.
        /// </summary>
        [HttpGet("charts")]
        public async Task<ActionResult<DashboardChartsDto>> GetCharts([FromQuery] string? professionalId, CancellationToken ct)
        {
            var timeZoneId = await GetTenantTimeZoneIdAsync(ct);
            var now = TimeZoneHelper.GetNow(timeZoneId);

            var effectiveProfessionalId = professionalId;
            var isRestricted = string.Equals(User.FindFirst("restrict_own_patients")?.Value, "true", StringComparison.OrdinalIgnoreCase);
            var isAdminOrSecretary = User.IsInRole("Admin") || User.IsInRole("SuperAdmin") || User.IsInRole("Secretary");
            if (isRestricted && !isAdminOrSecretary)
            {
                effectiveProfessionalId = _currentUserService.UserId;
            }

            var fiveYearsAgo = new DateTime(now.Year - 4, 1, 1);
            var query = _context.Appointments
                .AsNoTracking()
                .Where(a => a.Start >= fiveYearsAgo);

            if (!string.IsNullOrWhiteSpace(effectiveProfessionalId))
            {
                query = query.Where(a => a.ProfessionalId == effectiveProfessionalId);
            }

            var appts = await query
                .Select(a => new { a.Start, a.Status })
                .ToListAsync(ct);

            var dto = new DashboardChartsDto();

            // Últimos 12 meses (Mês a Mês)
            var currentMonthStart = new DateTime(now.Year, now.Month, 1);
            for (int i = 11; i >= 0; i--)
            {
                var mStart = currentMonthStart.AddMonths(-i);
                var mEnd = mStart.AddMonths(1);
                var bucket = appts.Where(a => a.Start >= mStart && a.Start < mEnd).ToList();
                dto.MonthlySeries.Add(new DashboardChartPointDto
                {
                    Label = mStart.ToString("MMM/yy", new System.Globalization.CultureInfo("pt-BR")),
                    AppointmentsCount = bucket.Count(a => a.Status != AppointmentStatus.Canceled),
                    CompletedCount = bucket.Count(a => a.Status == AppointmentStatus.Completed),
                    CanceledCount = bucket.Count(a => a.Status == AppointmentStatus.Canceled)
                });
            }

            // Últimos 5 anos (Anual)
            for (int y = now.Year - 4; y <= now.Year; y++)
            {
                var bucket = appts.Where(a => a.Start.Year == y).ToList();
                dto.AnnualSeries.Add(new DashboardChartPointDto
                {
                    Label = y.ToString(),
                    AppointmentsCount = bucket.Count(a => a.Status != AppointmentStatus.Canceled),
                    CompletedCount = bucket.Count(a => a.Status == AppointmentStatus.Completed),
                    CanceledCount = bucket.Count(a => a.Status == AppointmentStatus.Canceled)
                });
            }

            return Ok(dto);
        }

        /// <summary>
        /// DASH-02: Visão analítica consolidada de pacientes (retenção, presença, faltas, churn e planos).
        /// </summary>
        [HttpGet("patient-analytics")]
        public async Task<ActionResult<PatientAnalyticsDto>> GetPatientAnalytics(CancellationToken ct)
        {
            var timeZoneId = await GetTenantTimeZoneIdAsync(ct);
            var now = TimeZoneHelper.GetNow(timeZoneId);
            var startOfMonth = new DateTime(now.Year, now.Month, 1);
            var thirtyDaysAgo = now.AddDays(-30);

            var patients = await _context.Patients
                .AsNoTracking()
                .Select(p => new { p.Id, p.FullName, p.Phone, p.Active, p.CreatedAt })
                .ToListAsync(ct);

            var activePatientPlans = await _context.PatientPlans
                .AsNoTracking()
                .Include(pp => pp.Plan)
                .Where(pp => pp.Active)
                .ToListAsync(ct);

            var appointments = await _context.Appointments
                .AsNoTracking()
                .Select(a => new { a.PatientId, a.Start, a.Status })
                .ToListAsync(ct);

            var activePatients = patients.Where(p => p.Active).ToList();
            var activePlanPatientIds = activePatientPlans.Select(pp => pp.PatientId).ToHashSet();

            var apptsByPatient = appointments.GroupBy(a => a.PatientId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var churnRiskPatients = new List<PatientRetentionAlertDto>();
            foreach (var p in activePatients)
            {
                apptsByPatient.TryGetValue(p.Id, out var pAppts);
                var hasFuture = pAppts?.Any(a => a.Start >= now && a.Status == AppointmentStatus.Scheduled) == true;
                var lastAppt = pAppts?.OrderByDescending(a => a.Start).FirstOrDefault()?.Start;
                var absentCount = pAppts?.Count(a => a.Status == AppointmentStatus.Absent) ?? 0;

                if (!hasFuture && (!lastAppt.HasValue || lastAppt.Value < thirtyDaysAgo))
                {
                    churnRiskPatients.Add(new PatientRetentionAlertDto
                    {
                        PatientId = p.Id,
                        FullName = p.FullName,
                        Phone = p.Phone,
                        LastAppointment = lastAppt,
                        AbsentCount = absentCount
                    });
                }
            }

            var planBreakdown = activePatientPlans
                .GroupBy(pp => pp.Plan?.Name ?? "Sem Nome")
                .Select(g => new PlanDistributionItemDto
                {
                    PlanName = g.Key,
                    ActiveCount = g.Count(),
                    MonthlyRevenue = g.Sum(x => x.Price)
                })
                .OrderByDescending(x => x.ActiveCount)
                .ToList();

            var dto = new PatientAnalyticsDto
            {
                TotalActivePatients = activePatients.Count,
                TotalInactivePatients = patients.Count(p => !p.Active),
                PatientsWithActivePlan = activePatients.Count(p => activePlanPatientIds.Contains(p.Id)),
                PatientsWithoutActivePlan = activePatients.Count(p => !activePlanPatientIds.Contains(p.Id)),
                NewPatientsThisMonth = patients.Count(p => p.CreatedAt >= startOfMonth),
                ChurnRiskCount = churnRiskPatients.Count,
                TotalCompletedSessions = appointments.Count(a => a.Status == AppointmentStatus.Completed),
                TotalAbsentSessions = appointments.Count(a => a.Status == AppointmentStatus.Absent),
                TotalCanceledSessions = appointments.Count(a => a.Status == AppointmentStatus.Canceled),
                TotalRescheduledSessions = appointments.Count(a => a.Status == AppointmentStatus.Rescheduled),
                PlanBreakdown = planBreakdown,
                ChurnRiskPatients = churnRiskPatients.OrderBy(c => c.LastAppointment).Take(10).ToList()
            };

            return Ok(dto);
        }
    }
}
