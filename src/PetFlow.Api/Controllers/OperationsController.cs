using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Operations;
using PetFlow.Shared.Utils;

namespace PetFlow.Api.Controllers
{
    [ApiController]
    [Route("api/operations")]
    [Authorize]
    public class OperationsController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IAuditLogService _auditLogService;
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ILogger<OperationsController> _logger;

        private static readonly string[] DefaultAgendaPalette =
        {
            "#0284C7", "#7C3AED", "#059669", "#D97706", "#E11D48", "#0D9488", "#4F46E5", "#EA580C"
        };

        public OperationsController(
            IPetFlowDbContext context,
            ICurrentUserService currentUserService,
            UserManager<ApplicationUser> userManager,
            IAuditLogService auditLogService,
            IHttpClientFactory httpClientFactory,
            ILogger<OperationsController> logger)
        {
            _context = context;
            _currentUserService = currentUserService;
            _userManager = userManager;
            _auditLogService = auditLogService;
            _httpClientFactory = httpClientFactory;
            _logger = logger;
        }

        // =========================================================================
        // CAD-05: CLÍNICAS TERCEIRAS / PARCEIRAS
        // =========================================================================

        [HttpGet("partner-clinics")]
        public async Task<ActionResult<List<PartnerClinicDto>>> GetPartnerClinics(CancellationToken ct)
        {
            var clinics = await _context.PartnerClinics
                .OrderBy(c => c.Name)
                .Select(c => new PartnerClinicDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Phone = c.Phone,
                    Address = c.Address,
                    Notes = c.Notes,
                    Active = c.Active,
                    LinkedPatientsCount = _context.Patients.Count(p => p.PartnerClinicId == c.Id)
                })
                .ToListAsync(ct);

            return Ok(clinics);
        }

        [HttpPost("partner-clinics")]
        public async Task<ActionResult<PartnerClinicDto>> CreatePartnerClinic([FromBody] SavePartnerClinicDto dto, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(new { Message = "Nome da clínica parceira é obrigatório." });

            var entity = new PartnerClinic
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUserService.TenantId,
                Name = dto.Name.Trim(),
                Phone = dto.Phone?.Trim(),
                Address = dto.Address?.Trim(),
                Notes = dto.Notes?.Trim(),
                Active = dto.Active,
                CreatedAt = DateTime.UtcNow
            };

            _context.PartnerClinics.Add(entity);
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Create", "PartnerClinic", entity.Id.ToString(), $"Clínica parceira '{entity.Name}' criada.", null, entity);

            return Ok(new PartnerClinicDto
            {
                Id = entity.Id,
                Name = entity.Name,
                Phone = entity.Phone,
                Address = entity.Address,
                Notes = entity.Notes,
                Active = entity.Active,
                LinkedPatientsCount = 0
            });
        }

        [HttpPut("partner-clinics/{id:guid}")]
        public async Task<ActionResult<PartnerClinicDto>> UpdatePartnerClinic(Guid id, [FromBody] SavePartnerClinicDto dto, CancellationToken ct)
        {
            var entity = await _context.PartnerClinics.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (entity == null) return NotFound();

            entity.Name = dto.Name.Trim();
            entity.Phone = dto.Phone?.Trim();
            entity.Address = dto.Address?.Trim();
            entity.Notes = dto.Notes?.Trim();
            entity.Active = dto.Active;

            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Update", "PartnerClinic", entity.Id.ToString(), $"Clínica parceira '{entity.Name}' atualizada.", null, entity);

            var count = await _context.Patients.CountAsync(p => p.PartnerClinicId == entity.Id, ct);
            return Ok(new PartnerClinicDto
            {
                Id = entity.Id,
                Name = entity.Name,
                Phone = entity.Phone,
                Address = entity.Address,
                Notes = entity.Notes,
                Active = entity.Active,
                LinkedPatientsCount = count
            });
        }

        [HttpDelete("partner-clinics/{id:guid}")]
        public async Task<IActionResult> DeletePartnerClinic(Guid id, CancellationToken ct)
        {
            var entity = await _context.PartnerClinics.FirstOrDefaultAsync(c => c.Id == id, ct);
            if (entity == null) return NotFound();

            // Desvincula pacientes antes de excluir
            var linkedPatients = await _context.Patients.Where(p => p.PartnerClinicId == id).ToListAsync(ct);
            foreach (var p in linkedPatients) p.PartnerClinicId = null;

            _context.PartnerClinics.Remove(entity);
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Delete", "PartnerClinic", id.ToString(), $"Clínica parceira '{entity.Name}' excluída.", entity, null);

            return NoContent();
        }

        // =========================================================================
        // CAD-06: CATÁLOGO DE TIPOS DE ATENDIMENTO / SERVIÇOS
        // =========================================================================

        [HttpGet("service-types")]
        public async Task<ActionResult<List<ServiceTypeDto>>> GetServiceTypes(CancellationToken ct)
        {
            var list = await _context.ServiceTypes
                .OrderBy(s => s.Name)
                .Select(s => new ServiceTypeDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    DefaultDurationMinutes = s.DefaultDurationMinutes,
                    DefaultPrice = s.DefaultPrice,
                    ColorHex = s.ColorHex,
                    IsHomeCareDefault = s.IsHomeCareDefault,
                    Active = s.Active
                })
                .ToListAsync(ct);

            return Ok(list);
        }

        [HttpPost("service-types")]
        public async Task<ActionResult<ServiceTypeDto>> CreateServiceType([FromBody] SaveServiceTypeDto dto, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                return BadRequest(new { Message = "Nome do serviço é obrigatório." });

            var entity = new ServiceType
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUserService.TenantId,
                Name = dto.Name.Trim(),
                DefaultDurationMinutes = Math.Clamp(dto.DefaultDurationMinutes, 10, 480),
                DefaultPrice = Math.Max(0, dto.DefaultPrice),
                ColorHex = string.IsNullOrWhiteSpace(dto.ColorHex) ? "#1A7A8E" : dto.ColorHex.Trim(),
                IsHomeCareDefault = dto.IsHomeCareDefault,
                Active = dto.Active,
                CreatedAt = DateTime.UtcNow
            };

            _context.ServiceTypes.Add(entity);
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Create", "ServiceType", entity.Id.ToString(), $"Serviço '{entity.Name}' criado.", null, entity);

            return Ok(MapServiceType(entity));
        }

        [HttpPost("service-types/seed-defaults")]
        public async Task<ActionResult<List<ServiceTypeDto>>> SeedDefaultServiceTypes(CancellationToken ct)
        {
            var existing = await _context.ServiceTypes.AnyAsync(ct);
            if (!existing)
            {
                var defaults = new List<ServiceType>
                {
                    new() { TenantId = _currentUserService.TenantId, Name = "Fisioterapia", DefaultDurationMinutes = 60, DefaultPrice = 150m, ColorHex = "#0284C7", IsHomeCareDefault = false },
                    new() { TenantId = _currentUserService.TenantId, Name = "Pilates", DefaultDurationMinutes = 60, DefaultPrice = 120m, ColorHex = "#059669", IsHomeCareDefault = false },
                    new() { TenantId = _currentUserService.TenantId, Name = "Atendimento a Domicílio (Home Care)", DefaultDurationMinutes = 60, DefaultPrice = 200m, ColorHex = "#D97706", IsHomeCareDefault = true }
                };
                _context.ServiceTypes.AddRange(defaults);
                await _context.SaveChangesAsync(ct);
            }

            return await GetServiceTypes(ct);
        }

        [HttpPut("service-types/{id:guid}")]
        public async Task<ActionResult<ServiceTypeDto>> UpdateServiceType(Guid id, [FromBody] SaveServiceTypeDto dto, CancellationToken ct)
        {
            var entity = await _context.ServiceTypes.FirstOrDefaultAsync(s => s.Id == id, ct);
            if (entity == null) return NotFound();

            entity.Name = dto.Name.Trim();
            entity.DefaultDurationMinutes = Math.Clamp(dto.DefaultDurationMinutes, 10, 480);
            entity.DefaultPrice = Math.Max(0, dto.DefaultPrice);
            entity.ColorHex = string.IsNullOrWhiteSpace(dto.ColorHex) ? "#1A7A8E" : dto.ColorHex.Trim();
            entity.IsHomeCareDefault = dto.IsHomeCareDefault;
            entity.Active = dto.Active;

            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Update", "ServiceType", entity.Id.ToString(), $"Serviço '{entity.Name}' atualizado.", null, entity);

            return Ok(MapServiceType(entity));
        }

        [HttpDelete("service-types/{id:guid}")]
        public async Task<IActionResult> DeleteServiceType(Guid id, CancellationToken ct)
        {
            var entity = await _context.ServiceTypes.FirstOrDefaultAsync(s => s.Id == id, ct);
            if (entity == null) return NotFound();

            _context.ServiceTypes.Remove(entity);
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Delete", "ServiceType", id.ToString(), $"Serviço '{entity.Name}' excluído.", entity, null);

            return NoContent();
        }

        // =========================================================================
        // FIN-08 & APT-07: PROFISSIONAIS, CORES DA AGENDA E COMISSÕES
        // =========================================================================

        [HttpGet("professionals")]
        public async Task<ActionResult<List<ProfessionalCommissionConfigDto>>> GetProfessionalsConfig(CancellationToken ct)
        {
            var tenantId = _currentUserService.TenantId;
            var users = await _context.Users
                .Where(u => u.TenantId == tenantId)
                .OrderBy(u => u.FullName)
                .ToListAsync(ct);

            var result = new List<ProfessionalCommissionConfigDto>();
            for (int i = 0; i < users.Count; i++)
            {
                var u = users[i];
                var roles = await _userManager.GetRolesAsync(u);
                var role = roles.FirstOrDefault() ?? "Professional";

                result.Add(new ProfessionalCommissionConfigDto
                {
                    UserId = u.Id,
                    FullName = u.FullName,
                    Nickname = u.Nickname,
                    Email = u.Email,
                    Role = role,
                    CommissionType = u.CommissionType,
                    CommissionValue = u.CommissionValue,
                    AgendaColor = string.IsNullOrWhiteSpace(u.AgendaColor)
                        ? DefaultAgendaPalette[i % DefaultAgendaPalette.Length]
                        : u.AgendaColor
                });
            }

            return Ok(result);
        }

        [HttpPut("professionals/{userId}/commission")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<ActionResult<ProfessionalCommissionConfigDto>> UpdateProfessionalCommission(
            string userId, [FromBody] UpdateProfessionalCommissionDto dto, CancellationToken ct)
        {
            var tenantId = _currentUserService.TenantId;
            var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId && u.TenantId == tenantId, ct);
            if (user == null) return NotFound(new { Message = "Profissional não encontrado neste estúdio." });

            if (dto.CommissionType == CommissionType.Percentage && (dto.CommissionValue < 0 || dto.CommissionValue > 100))
                return BadRequest(new { Message = "O percentual de comissão deve estar entre 0% e 100%." });

            user.CommissionType = dto.CommissionType;
            user.CommissionValue = Math.Max(0, dto.CommissionValue);
            if (!string.IsNullOrWhiteSpace(dto.AgendaColor))
            {
                user.AgendaColor = dto.AgendaColor.Trim();
            }

            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("UpdateCommission", "ApplicationUser", user.Id,
                $"Comissão de {user.FullName} atualizada: {user.CommissionType} = {user.CommissionValue}.", null,
                new { user.CommissionType, user.CommissionValue, user.AgendaColor });

            var roles = await _userManager.GetRolesAsync(user);
            return Ok(new ProfessionalCommissionConfigDto
            {
                UserId = user.Id,
                FullName = user.FullName,
                Nickname = user.Nickname,
                Email = user.Email,
                Role = roles.FirstOrDefault() ?? "Professional",
                CommissionType = user.CommissionType,
                CommissionValue = user.CommissionValue,
                AgendaColor = user.AgendaColor ?? "#1A7A8E"
            });
        }

        // =========================================================================
        // FIN-09: RELATÓRIO DE ATENDIMENTOS POR PROFISSIONAL & COMISSÕES
        // =========================================================================

        [HttpGet("commissions/report")]
        public async Task<ActionResult<ProfessionalCommissionReportDto>> GetCommissionReport(
            [FromQuery] DateTime? start,
            [FromQuery] DateTime? end,
            [FromQuery] string? professionalId,
            CancellationToken ct)
        {
            var report = await BuildCommissionReportAsync(start, end, professionalId, ct);
            return Ok(report);
        }

        [HttpGet("commissions/report/csv")]
        public async Task<IActionResult> ExportCommissionReportCsv(
            [FromQuery] DateTime? start,
            [FromQuery] DateTime? end,
            [FromQuery] string? professionalId,
            CancellationToken ct)
        {
            var report = await BuildCommissionReportAsync(start, end, professionalId, ct);
            var sb = new StringBuilder();
            sb.AppendLine("Data;Horario;Profissional;Paciente;ClinicaParceira;Servico;Status;HomeCare;ValorServico;Deslocamento;Comissao");

            foreach (var s in report.Sessions)
            {
                sb.AppendLine(string.Join(';', new[]
                {
                    s.Start.ToString("dd/MM/yyyy"),
                    $"{s.Start:HH:mm}-{s.End:HH:mm}",
                    SanitizeCsv(s.ProfessionalName),
                    SanitizeCsv(s.PatientName),
                    SanitizeCsv(s.PartnerClinicName ?? "-"),
                    SanitizeCsv(s.ServiceTypeName),
                    s.Status.ToString(),
                    s.IsHomeCare ? "Sim" : "Nao",
                    s.ServicePrice.ToString("F2", CultureInfo.InvariantCulture),
                    s.TravelCost.ToString("F2", CultureInfo.InvariantCulture),
                    s.CommissionAmount.ToString("F2", CultureInfo.InvariantCulture)
                }));
            }

            var preamble = Encoding.UTF8.GetPreamble();
            var content = Encoding.UTF8.GetBytes(sb.ToString());
            var bytes = preamble.Concat(content).ToArray();
            var fileName = $"relatorio_comissoes_{report.StartDate:yyyyMMdd}_{report.EndDate:yyyyMMdd}.csv";
            return File(bytes, "text/csv; charset=utf-8", fileName);
        }

        private async Task<ProfessionalCommissionReportDto> BuildCommissionReportAsync(
            DateTime? start, DateTime? end, string? professionalId, CancellationToken ct)
        {
            var startDate = (start ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)).Date;
            var endDate = (end ?? DateTime.Today).Date;
            var endExclusive = endDate.AddDays(1);

            var tenantId = _currentUserService.TenantId;
            var users = await _context.Users
                .Where(u => u.TenantId == tenantId)
                .OrderBy(u => u.FullName)
                .ToListAsync(ct);

            var userMap = users.Select((u, idx) => new
            {
                User = u,
                Color = string.IsNullOrWhiteSpace(u.AgendaColor) ? DefaultAgendaPalette[idx % DefaultAgendaPalette.Length] : u.AgendaColor
            }).ToDictionary(x => x.User.Id, x => x);

            var query = _context.Appointments
                .Include(a => a.Patient).ThenInclude(p => p.PartnerClinic)
                .Include(a => a.ServiceType)
                .Where(a => a.Start >= startDate && a.Start < endExclusive);

            if (!string.IsNullOrWhiteSpace(professionalId))
            {
                query = query.Where(a => a.ProfessionalId == professionalId);
            }

            var appointments = await query.OrderBy(a => a.Start).ToListAsync(ct);

            var report = new ProfessionalCommissionReportDto
            {
                StartDate = startDate,
                EndDate = endDate
            };

            var summaries = new Dictionary<string, ProfessionalCommissionSummaryDto>();

            foreach (var appt in appointments)
            {
                var profKey = string.IsNullOrWhiteSpace(appt.ProfessionalId) ? "unassigned" : appt.ProfessionalId;
                userMap.TryGetValue(profKey, out var profInfo);

                var profName = profInfo?.User.FullName ?? "Sem Profissional";
                var profColor = profInfo?.Color ?? "#64748B";
                var commType = profInfo?.User.CommissionType ?? CommissionType.Percentage;
                var commRuleVal = profInfo?.User.CommissionValue ?? 0m;

                if (!summaries.TryGetValue(profKey, out var summary))
                {
                    summary = new ProfessionalCommissionSummaryDto
                    {
                        ProfessionalId = profKey,
                        ProfessionalName = profName,
                        AgendaColor = profColor,
                        CommissionType = commType,
                        CommissionRuleValue = commRuleVal
                    };
                    summaries[profKey] = summary;
                }

                var servicePrice = appt.ServicePrice ?? appt.ServiceType?.DefaultPrice ?? 0m;
                var travelCost = appt.HomeCareTravelCost ?? 0m;
                decimal commission = 0m;

                if (appt.Status == AppointmentStatus.Completed)
                {
                    summary.CompletedSessions++;
                    summary.TotalServiceValue += servicePrice;
                    summary.TotalTravelCost += travelCost;

                    if (appt.CommissionAmount.HasValue)
                    {
                        commission = appt.CommissionAmount.Value;
                    }
                    else if (commRuleVal > 0)
                    {
                        commission = commType == CommissionType.FixedPerSession
                            ? Math.Round(commRuleVal, 2)
                            : Math.Round(servicePrice * (commRuleVal / 100m), 2);
                    }

                    summary.TotalCommission += commission;
                }
                else if (appt.Status == AppointmentStatus.Absent)
                {
                    summary.AbsentSessions++;
                }
                else if (appt.Status != AppointmentStatus.Canceled)
                {
                    summary.ScheduledSessions++;
                }

                report.Sessions.Add(new ProfessionalSessionDetailDto
                {
                    AppointmentId = appt.Id,
                    Start = appt.Start,
                    End = appt.End,
                    ProfessionalId = profKey,
                    ProfessionalName = profName,
                    PatientName = appt.Patient?.FullName ?? "Paciente",
                    PartnerClinicName = appt.Patient?.PartnerClinic?.Name,
                    ServiceTypeName = appt.ServiceType?.Name ?? (appt.IsHomeCare ? "Home Care" : "Atendimento"),
                    Status = appt.Status,
                    IsHomeCare = appt.IsHomeCare,
                    ServicePrice = servicePrice,
                    TravelCost = travelCost,
                    CommissionAmount = commission
                });
            }

            report.Professionals = summaries.Values
                .OrderByDescending(p => p.CompletedSessions)
                .ThenBy(p => p.ProfessionalName)
                .ToList();

            report.TotalCompletedSessions = report.Professionals.Sum(p => p.CompletedSessions);
            report.TotalServiceRevenue = report.Professionals.Sum(p => p.TotalServiceValue);
            report.TotalTravelCost = report.Professionals.Sum(p => p.TotalTravelCost);
            report.TotalCommissionPayable = report.Professionals.Sum(p => p.TotalCommission);

            return report;
        }

        // =========================================================================
        // APT-08: HOME CARE PRO — CONFIGURAÇÕES E CÁLCULO DE DISTÂNCIA / DESLOCAMENTO
        // =========================================================================

        [HttpGet("homecare/settings")]
        public async Task<ActionResult<HomeCareSettingsDto>> GetHomeCareSettings(CancellationToken ct)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == _currentUserService.TenantId, ct);
            if (tenant == null) return NotFound();

            return Ok(new HomeCareSettingsDto
            {
                HomeCareCostPerKm = tenant.HomeCareCostPerKm,
                HomeCareFixedFee = tenant.HomeCareFixedFee,
                ClinicFullAddress = BuildTenantAddress(tenant)
            });
        }

        [HttpPut("homecare/settings")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<ActionResult<HomeCareSettingsDto>> UpdateHomeCareSettings([FromBody] HomeCareSettingsDto dto, CancellationToken ct)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == _currentUserService.TenantId, ct);
            if (tenant == null) return NotFound();

            tenant.HomeCareCostPerKm = Math.Max(0, dto.HomeCareCostPerKm);
            tenant.HomeCareFixedFee = Math.Max(0, dto.HomeCareFixedFee);

            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("UpdateHomeCareSettings", "Tenant", tenant.Id.ToString(),
                $"Tarifas Home Care atualizadas: R$ {tenant.HomeCareCostPerKm:F2}/km + taxa fixa R$ {tenant.HomeCareFixedFee:F2}.", null, dto);

            return Ok(new HomeCareSettingsDto
            {
                HomeCareCostPerKm = tenant.HomeCareCostPerKm,
                HomeCareFixedFee = tenant.HomeCareFixedFee,
                ClinicFullAddress = BuildTenantAddress(tenant)
            });
        }

        [HttpPost("homecare/estimate-distance")]
        public async Task<ActionResult<HomeCareDistanceResponseDto>> EstimateHomeCareDistance(
            [FromBody] HomeCareDistanceRequestDto request, CancellationToken ct)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == _currentUserService.TenantId, ct);
            var origin = string.IsNullOrWhiteSpace(request.OriginAddress)
                ? BuildTenantAddress(tenant)
                : request.OriginAddress.Trim();

            var costPerKm = request.CustomCostPerKm ?? tenant?.HomeCareCostPerKm ?? 0m;
            var fixedFee = request.CustomFixedFee ?? tenant?.HomeCareFixedFee ?? 0m;

            var mapsUrl = HomeCareHelper.BuildGoogleMapsDirectionsUrl(origin, request.DestinationAddress);
            var wazeUrl = HomeCareHelper.BuildWazeUrl(request.DestinationAddress);

            if (string.IsNullOrWhiteSpace(origin))
            {
                return Ok(new HomeCareDistanceResponseDto
                {
                    Success = false,
                    Message = "Cadastre o endereço da clínica em Configurações para cálculo automático de distância, ou informe os km manualmente.",
                    CostPerKmUsed = costPerKm,
                    FixedFeeUsed = fixedFee,
                    EstimatedTravelCost = fixedFee,
                    GoogleMapsDirectionsUrl = mapsUrl,
                    WazeUrl = wazeUrl
                });
            }

            try
            {
                var origCoords = await GeocodeNominatimAsync(origin, ct);
                var destCoords = await GeocodeNominatimAsync(request.DestinationAddress, ct);

                if (origCoords == null || destCoords == null)
                {
                    return Ok(new HomeCareDistanceResponseDto
                    {
                        Success = false,
                        Message = "Não foi possível localizar automaticamente um dos endereços. Você pode preencher os km manualmente.",
                        CostPerKmUsed = costPerKm,
                        FixedFeeUsed = fixedFee,
                        EstimatedTravelCost = fixedFee,
                        GoogleMapsDirectionsUrl = mapsUrl,
                        WazeUrl = wazeUrl
                    });
                }

                var oneWayKm = HomeCareHelper.CalculateHaversineRoadKm(origCoords.Value.Lat, origCoords.Value.Lon, destCoords.Value.Lat, destCoords.Value.Lon);
                var effectiveKm = request.RoundTrip ? Math.Round(oneWayKm * 2m, 2) : oneWayKm;
                var travelCost = HomeCareHelper.CalculateTravelCost(oneWayKm, costPerKm, fixedFee, request.RoundTrip);

                return Ok(new HomeCareDistanceResponseDto
                {
                    Success = true,
                    Message = request.RoundTrip
                        ? $"Distância estimada: {oneWayKm:N1} km (ida e volta: {effectiveKm:N1} km)."
                        : $"Distância estimada (somente ida): {oneWayKm:N1} km.",
                    DistanceKm = oneWayKm,
                    EffectiveDistanceKm = effectiveKm,
                    CostPerKmUsed = costPerKm,
                    FixedFeeUsed = fixedFee,
                    EstimatedTravelCost = travelCost,
                    GoogleMapsDirectionsUrl = mapsUrl,
                    WazeUrl = wazeUrl
                });
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[HomeCare] Falha ao estimar distância via Nominatim. TenantId={TenantId}, Destination={Destination}",
                    _currentUserService.TenantId, request.DestinationAddress);
                return Ok(new HomeCareDistanceResponseDto
                {
                    Success = false,
                    Message = "Serviço de geolocalização indisponível no momento. Informe a distância manualmente.",
                    CostPerKmUsed = costPerKm,
                    FixedFeeUsed = fixedFee,
                    EstimatedTravelCost = fixedFee,
                    GoogleMapsDirectionsUrl = mapsUrl,
                    WazeUrl = wazeUrl
                });
            }
        }

        // =========================================================================
        // SPRINT P1: FECHAMENTO CLÍNICO-FINANCEIRO (EXTRATOS + EVOLUÇÕES)
        // =========================================================================

        [HttpGet("closing-report")]
        public async Task<ActionResult<ClinicalClosingReportDto>> GetClinicalClosingReport(
            [FromQuery] DateTime? start,
            [FromQuery] DateTime? end,
            [FromQuery] string? professionalId = null,
            [FromQuery] Guid? partnerClinicId = null,
            CancellationToken ct = default)
        {
            var startDate = (start ?? new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1)).Date;
            var endDate = (end ?? DateTime.Today).Date;
            var endExclusive = endDate.AddDays(1);

            var apptsQuery = _context.Appointments
                .AsNoTracking()
                .Include(a => a.Patient!)
                    .ThenInclude(p => p.PartnerClinic)
                .Include(a => a.ServiceType)
                .Where(a => a.Start >= startDate && a.Start < endExclusive && a.Status != AppointmentStatus.Canceled);

            if (!string.IsNullOrWhiteSpace(professionalId))
                apptsQuery = apptsQuery.Where(a => a.ProfessionalId == professionalId);

            if (partnerClinicId.HasValue)
                apptsQuery = apptsQuery.Where(a => a.Patient != null && a.Patient.PartnerClinicId == partnerClinicId.Value);

            var appointments = await apptsQuery
                .OrderBy(a => a.Start)
                .ToListAsync(ct);

            var patientIds = appointments
                .Where(a => a.PatientId != Guid.Empty)
                .Select(a => a.PatientId)
                .Distinct()
                .ToList();

            var evolutionsByPatient = patientIds.Count > 0
                ? (await _context.Evolutions
                    .AsNoTracking()
                    .Where(e => patientIds.Contains(e.PatientId) && e.Date >= startDate && e.Date < endExclusive)
                    .OrderBy(e => e.Date)
                    .ToListAsync(ct))
                    .GroupBy(e => e.PatientId)
                    .ToDictionary(g => g.Key, g => g.ToList())
                : new Dictionary<Guid, List<Evolution>>();

            var profIds = appointments
                .Where(a => !string.IsNullOrWhiteSpace(a.ProfessionalId))
                .Select(a => a.ProfessionalId!)
                .Distinct()
                .ToList();

            var profNames = profIds.Count > 0
                ? await _context.Users
                    .AsNoTracking()
                    .Where(u => profIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id, u => string.IsNullOrWhiteSpace(u.FullName) ? (u.UserName ?? "Profissional") : u.FullName, ct)
                : new Dictionary<string, string>();

            var patientSummaries = new List<PatientClosingSummaryDto>();

            foreach (var group in appointments.GroupBy(a => a.PatientId))
            {
                var first = group.First();
                var patient = first.Patient;
                if (patient == null) continue;

                var sessions = group.Select(a =>
                {
                    var pName = !string.IsNullOrWhiteSpace(a.ProfessionalId) && profNames.TryGetValue(a.ProfessionalId, out var name)
                        ? name
                        : "Profissional";
                    var price = a.ServicePrice ?? a.ServiceType?.DefaultPrice ?? 0m;
                    return new PatientClosingSessionDto
                    {
                        AppointmentId = a.Id,
                        Start = a.Start,
                        End = a.End,
                        ProfessionalName = pName,
                        ServiceTypeName = a.ServiceType?.Name ?? "Atendimento",
                        Status = a.Status,
                        ServicePrice = price,
                        IsHomeCare = a.IsHomeCare
                    };
                }).ToList();

                var evols = evolutionsByPatient.TryGetValue(patient.Id, out var eList)
                    ? eList.Select(e => new PatientClosingEvolutionDto
                    {
                        Id = e.Id,
                        Date = e.Date,
                        Content = e.Content
                    }).ToList()
                    : new List<PatientClosingEvolutionDto>();

                var completed = sessions.Where(s => s.Status == AppointmentStatus.Completed).ToList();
                var absentCount = sessions.Count(s => s.Status == AppointmentStatus.Absent);

                patientSummaries.Add(new PatientClosingSummaryDto
                {
                    PatientId = patient.Id,
                    PatientName = patient.FullName,
                    PatientPhone = patient.Phone,
                    PartnerClinicId = patient.PartnerClinicId,
                    PartnerClinicName = patient.PartnerClinic?.Name,
                    ProfessionalNames = sessions.Select(s => s.ProfessionalName).Distinct().OrderBy(n => n).ToList(),
                    CompletedSessionsCount = completed.Count,
                    AbsentSessionsCount = absentCount,
                    TotalValue = completed.Sum(s => s.ServicePrice),
                    Sessions = sessions,
                    Evolutions = evols
                });
            }

            patientSummaries = patientSummaries.OrderBy(p => p.PatientName).ToList();

            return Ok(new ClinicalClosingReportDto
            {
                StartDate = startDate,
                EndDate = endDate,
                TotalPatients = patientSummaries.Count,
                TotalCompletedSessions = patientSummaries.Sum(p => p.CompletedSessionsCount),
                TotalEvolutions = patientSummaries.Sum(p => p.Evolutions.Count),
                TotalValue = patientSummaries.Sum(p => p.TotalValue),
                Patients = patientSummaries
            });
        }

        private async Task<(double Lat, double Lon)?> GeocodeNominatimAsync(string address, CancellationToken ct)
        {
            var client = _httpClientFactory.CreateClient();
            client.Timeout = TimeSpan.FromSeconds(5);
            using var req = new HttpRequestMessage(HttpMethod.Get,
                $"https://nominatim.openstreetmap.org/search?format=json&limit=1&q={Uri.EscapeDataString(address)}");
            req.Headers.UserAgent.ParseAdd("PetFlow-MeuFisio/1.0");

            using var resp = await client.SendAsync(req, ct);
            if (!resp.IsSuccessStatusCode) return null;

            using var stream = await resp.Content.ReadAsStreamAsync(ct);
            using var doc = await JsonDocument.ParseAsync(stream, cancellationToken: ct);
            if (doc.RootElement.ValueKind != JsonValueKind.Array || doc.RootElement.GetArrayLength() == 0)
                return null;

            var first = doc.RootElement[0];
            if (double.TryParse(first.GetProperty("lat").GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var lat) &&
                double.TryParse(first.GetProperty("lon").GetString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var lon))
            {
                return (lat, lon);
            }

            return null;
        }

        private static string? BuildTenantAddress(Tenant? t)
        {
            if (t == null) return null;
            var parts = new[] { t.Street, t.Number, t.Neighborhood, t.City, t.State, t.ZipCode }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToArray();
            return parts.Length > 0 ? string.Join(", ", parts) : null;
        }

        private static ServiceTypeDto MapServiceType(ServiceType s) => new()
        {
            Id = s.Id,
            Name = s.Name,
            DefaultDurationMinutes = s.DefaultDurationMinutes,
            DefaultPrice = s.DefaultPrice,
            ColorHex = s.ColorHex,
            IsHomeCareDefault = s.IsHomeCareDefault,
            Active = s.Active
        };

        private static string SanitizeCsv(string? value)
        {
            if (string.IsNullOrEmpty(value)) return "";
            var v = value.Replace(';', ',').Replace("\r", " ").Replace("\n", " ").Trim();
            if (v.Length > 0 && (v[0] == '=' || v[0] == '+' || v[0] == '-' || v[0] == '@'))
            {
                v = "'" + v;
            }
            return v;
        }
    }
}
