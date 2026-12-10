using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using PetFlow.Api.Hubs;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Services;
using PetFlow.Shared.DTOs.Notifications;

namespace PetFlow.Api.Controllers
{
    [ApiController]
    [Route("api/app-notifications")]
    [Authorize]
    public class AppNotificationsController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IHubContext<NotificationsHub> _hubContext;
        private readonly IBirthdayNotificationRunner _birthdayRunner;
        private readonly ITelegramAlertService _telegramAlertService;
        private readonly ILogger<AppNotificationsController> _logger;

        public AppNotificationsController(
            IPetFlowDbContext context,
            ICurrentUserService currentUser,
            IHubContext<NotificationsHub> hubContext,
            IBirthdayNotificationRunner birthdayRunner,
            ITelegramAlertService telegramAlertService,
            ILogger<AppNotificationsController> logger)
        {
            _context = context;
            _currentUser = currentUser;
            _hubContext = hubContext;
            _birthdayRunner = birthdayRunner;
            _telegramAlertService = telegramAlertService;
            _logger = logger;
        }

        [HttpGet]
        public async Task<ActionResult<List<AppNotificationDto>>> GetMyNotifications([FromQuery] int take = 30, CancellationToken ct = default)
        {
            var userId = _currentUser.UserId;
            var items = await _context.AppNotifications
                .Where(n => n.Channel == "InApp" && (n.TargetUserId == null || n.TargetUserId == userId))
                .OrderByDescending(n => n.CreatedAt)
                .Take(Math.Clamp(take, 1, 100))
                .Select(n => MapToDto(n))
                .ToListAsync(ct);

            return Ok(items);
        }

        [HttpPost("{id:guid}/read")]
        public async Task<IActionResult> MarkAsRead(Guid id, CancellationToken ct)
        {
            var entity = await _context.AppNotifications.FirstOrDefaultAsync(n => n.Id == id, ct);
            if (entity == null) return NotFound();

            entity.ReadAt ??= DateTime.UtcNow;
            entity.Status = "Read";
            await _context.SaveChangesAsync(ct);
            return Ok();
        }

        [HttpPost("read-all")]
        public async Task<IActionResult> MarkAllAsRead(CancellationToken ct)
        {
            var userId = _currentUser.UserId;
            var unread = await _context.AppNotifications
                .Where(n => n.Channel == "InApp" && n.ReadAt == null && (n.TargetUserId == null || n.TargetUserId == userId))
                .ToListAsync(ct);

            var now = DateTime.UtcNow;
            foreach (var n in unread)
            {
                n.ReadAt = now;
                n.Status = "Read";
            }

            if (unread.Count > 0)
                await _context.SaveChangesAsync(ct);

            return Ok(new { MarkedCount = unread.Count });
        }

        [HttpPost]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<ActionResult<AppNotificationDto>> SendNotification([FromBody] CreateAppNotificationDto dto, CancellationToken ct)
        {
            var entity = new AppNotification
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUser.TenantId,
                TargetUserId = dto.TargetUserId,
                PatientId = dto.PatientId,
                Channel = string.IsNullOrWhiteSpace(dto.Channel) ? "InApp" : dto.Channel,
                Category = string.IsNullOrWhiteSpace(dto.Category) ? "System" : dto.Category,
                Title = dto.Title.Trim(),
                Message = dto.Message.Trim(),
                ActionUrl = dto.ActionUrl,
                Status = "Delivered",
                CreatedAt = DateTime.UtcNow
            };

            _context.AppNotifications.Add(entity);
            await _context.SaveChangesAsync(ct);

            var mapped = MapToDto(entity);
            var groupName = string.IsNullOrWhiteSpace(entity.TargetUserId)
                ? $"tenant:{_currentUser.TenantId}"
                : $"user:{entity.TargetUserId}";

            await _hubContext.Clients.Group(groupName).SendAsync("ReceiveNotification", mapped, ct);
            return Ok(mapped);
        }

        // DASH-01: Dashboard de Mensagens & Notificações Enviadas (E-mail + In-App/Push)
        [HttpGet("metrics")]
        public async Task<ActionResult<NotificationMetricsDashboardDto>> GetMetrics([FromQuery] int days = 30, CancellationToken ct = default)
        {
            var window = Math.Clamp(days, 1, 365);
            var since = DateTime.UtcNow.AddDays(-window);

            var items = await _context.AppNotifications
                .Where(n => n.CreatedAt >= since)
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync(ct);

            var dashboard = new NotificationMetricsDashboardDto
            {
                DaysWindow = window,
                TotalSent = items.Count,
                TotalReadOrDelivered = items.Count(n => n.Status == "Read" || n.Status == "Delivered"),
                TotalPending = items.Count(n => n.Status == "Pending" || n.Status == "Sent"),
                TotalFailed = items.Count(n => n.Status == "Failed"),
                EmailCount = items.Count(n => n.Channel == "Email"),
                InAppCount = items.Count(n => n.Channel == "InApp"),
                WebPushCount = items.Count(n => n.Channel == "WebPush"),
                BirthdayNotificationsCount = items.Count(n => n.Category == "Birthday"),
                RecentItems = items.Take(50).Select(MapToDto).ToList()
            };

            return Ok(dashboard);
        }

        // INT-06: Disparo sob demanda da verificação de aniversariantes do dia
        [HttpPost("run-birthdays")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<ActionResult> RunBirthdaysNow(CancellationToken ct)
        {
            var count = await _birthdayRunner.ProcessBirthdaysForTenantAsync(_currentUser.TenantId, DateTime.Today, ct);
            if (count > 0)
            {
                await _hubContext.Clients.Group($"tenant:{_currentUser.TenantId}")
                    .SendAsync("RefreshNotifications", ct);
            }

            return Ok(new { CreatedNotifications = count, Message = count > 0 ? $"{count} notificação(ões) de aniversário processada(s)." : "Nenhum aniversariante pendente para hoje." });
        }

        // DEP-04: Captura centralizada de exceções do Frontend Blazor WASM
        [HttpPost("client-error")]
        public async Task<IActionResult> ReportClientError([FromBody] ClientErrorReportDto dto, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(dto.Message)) return BadRequest();

            _logger.LogError("Blazor WASM ClientError em {Route} (Tenant {TenantId}): {Message}",
                dto.Route, _currentUser.TenantId, dto.Message);

            _context.SystemExceptionLogs.Add(new SystemExceptionLog
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUser.TenantId == Guid.Empty ? null : _currentUser.TenantId,
                UserId = _currentUser.UserId,
                UserEmail = User.Identity?.Name,
                Path = dto.Route ?? "/blazor-client",
                Method = "CLIENT",
                ExceptionType = "BlazorClientError",
                Message = dto.Message.Length > 1000 ? dto.Message[..1000] : dto.Message,
                StackTrace = dto.StackTrace,
                Timestamp = DateTime.UtcNow,
                IsResolved = false
            });

            await _context.SaveChangesAsync(ct);
            return Ok();
        }

        // DEP-03: Teste manual de alerta Healthcheck no Telegram
        [HttpPost("health/test-telegram")]
        [Authorize(Roles = "SuperAdmin")]
        public async Task<IActionResult> TestTelegramHealthAlert(CancellationToken ct)
        {
            var (sent, details) = await _telegramAlertService.SendAlertAsync(
                $"🩺 <b>PetFlow — Teste de Healthcheck</b>\n" +
                $"Status: ✅ API e Monitoramento operando normalmente ({DateTime.UtcNow:dd/MM/yyyy HH:mm:ss} UTC).", ct);

            return Ok(new { Sent = sent, Details = details });
        }

        // =========================================================================
        // P3 / TH2-22: PREFERÊNCIAS DE NOTIFICAÇÃO & FEED INTELIGENTE ACIONÁVEL (SEM E-MAILS OPERACIONAIS)
        // =========================================================================

        [HttpGet("preferences")]
        public async Task<ActionResult<NotificationPreferenceDto>> GetPreferences(CancellationToken ct)
        {
            var userId = _currentUser.UserId ?? "";
            var pref = await _context.NotificationPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
            if (pref == null) return Ok(new NotificationPreferenceDto());

            return Ok(new NotificationPreferenceDto
            {
                NextAppointmentEnabled = pref.NextAppointmentEnabled,
                BirthdayEnabled = pref.BirthdayEnabled,
                PaymentOverdueEnabled = pref.PaymentOverdueEnabled,
                PlanRenewalEnabled = pref.PlanRenewalEnabled,
                PendingEvolutionEnabled = pref.PendingEvolutionEnabled,
                HomeCareDepartureEnabled = pref.HomeCareDepartureEnabled,
                ChurnRiskEnabled = pref.ChurnRiskEnabled,
                PendingContractEnabled = pref.PendingContractEnabled
            });
        }

        [HttpPut("preferences")]
        public async Task<ActionResult<NotificationPreferenceDto>> SavePreferences([FromBody] NotificationPreferenceDto dto, CancellationToken ct)
        {
            var userId = _currentUser.UserId ?? "";
            var pref = await _context.NotificationPreferences.FirstOrDefaultAsync(p => p.UserId == userId, ct);
            if (pref == null)
            {
                pref = new NotificationPreference
                {
                    Id = Guid.NewGuid(),
                    TenantId = _currentUser.TenantId,
                    UserId = userId
                };
                _context.NotificationPreferences.Add(pref);
            }

            pref.NextAppointmentEnabled = dto.NextAppointmentEnabled;
            pref.BirthdayEnabled = dto.BirthdayEnabled;
            pref.PaymentOverdueEnabled = dto.PaymentOverdueEnabled;
            pref.PlanRenewalEnabled = dto.PlanRenewalEnabled;
            pref.PendingEvolutionEnabled = dto.PendingEvolutionEnabled;
            pref.HomeCareDepartureEnabled = dto.HomeCareDepartureEnabled;
            pref.ChurnRiskEnabled = dto.ChurnRiskEnabled;
            pref.PendingContractEnabled = dto.PendingContractEnabled;
            pref.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync(ct);
            return Ok(dto);
        }

        [HttpGet("smart-feed")]
        public async Task<ActionResult<List<SmartNotificationItemDto>>> GetSmartFeed(CancellationToken ct)
        {
            var userId = _currentUser.UserId ?? "";
            var pref = await _context.NotificationPreferences.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == userId, ct)
                ?? new NotificationPreference();

            var tenant = await _context.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _currentUser.TenantId, ct);
            var now = PetFlow.Shared.Utils.TimeZoneHelper.GetNow(tenant?.TimeZoneId);
            var today = now.Date;
            var tomorrow = today.AddDays(1);

            var isRestricted = string.Equals(User.FindFirst("restrict_own_patients")?.Value, "true", StringComparison.OrdinalIgnoreCase);
            var isAdminOrSecretary = User.IsInRole("Admin") || User.IsInRole("SuperAdmin") || User.IsInRole("Secretary");
            var filterOwn = isRestricted && !isAdminOrSecretary;
            var canFinance = PetFlow.Shared.Constants.StudioModules.HasAccess(User, PetFlow.Shared.Constants.StudioModules.Finance);

            var feed = new List<SmartNotificationItemDto>();

            // 1. Próximo Atendimento (com Confirmar Presença / Falta / WhatsApp)
            if (pref.NextAppointmentEnabled)
            {
                var nextQuery = _context.Appointments.AsNoTracking().Include(a => a.Patient)
                    .Where(a => a.Start >= now.AddMinutes(-15) && a.Start < tomorrow &&
                                a.Status != AppointmentStatus.Canceled && a.Status != AppointmentStatus.Completed && a.Status != AppointmentStatus.Absent);
                if (filterOwn) nextQuery = nextQuery.Where(a => a.ProfessionalId == userId);

                var nextAppt = await nextQuery.OrderBy(a => a.Start).FirstOrDefaultAsync(ct);
                if (nextAppt != null)
                {
                    var pName = nextAppt.Patient?.FullName ?? "Paciente";
                    var pPhone = nextAppt.Patient?.Phone;
                    feed.Add(new SmartNotificationItemDto
                    {
                        Type = "NextAppointment",
                        Badge = nextAppt.Start.ToString("HH:mm"),
                        Title = $"Próximo Atendimento: {pName}",
                        Message = $"Hoje às {nextAppt.Start:HH:mm}–{nextAppt.End:HH:mm}" + (nextAppt.IsHomeCare ? $" • Home Care ({nextAppt.HomeCareAddress})" : ""),
                        AppointmentId = nextAppt.Id,
                        PatientId = nextAppt.PatientId,
                        PatientName = pName,
                        PatientPhone = pPhone,
                        WhatsAppUrl = BuildWhatsAppUrl(pPhone, $"Olá {pName.Split(' ')[0]}! Confirmando nosso atendimento hoje às {nextAppt.Start:HH:mm}."),
                        WazeUrl = nextAppt.IsHomeCare && !string.IsNullOrWhiteSpace(nextAppt.HomeCareAddress) ? PetFlow.Shared.Utils.HomeCareHelper.BuildWazeUrl(nextAppt.HomeCareAddress) : null,
                        GoogleMapsUrl = nextAppt.IsHomeCare && !string.IsNullOrWhiteSpace(nextAppt.HomeCareAddress) ? PetFlow.Shared.Utils.HomeCareHelper.BuildGoogleMapsUrl(nextAppt.HomeCareAddress) : null,
                        ActionUrl = "/agenda"
                    });
                }
            }

            // 2. Saída para Home Care (próximos 45 min)
            if (pref.HomeCareDepartureEnabled)
            {
                var hcQuery = _context.Appointments.AsNoTracking().Include(a => a.Patient)
                    .Where(a => a.IsHomeCare && a.Start >= now && a.Start <= now.AddMinutes(45) && a.Status != AppointmentStatus.Canceled);
                if (filterOwn) hcQuery = hcQuery.Where(a => a.ProfessionalId == userId);
                var hcList = await hcQuery.OrderBy(a => a.Start).Take(2).ToListAsync(ct);
                foreach (var hc in hcList)
                {
                    var pName = hc.Patient?.FullName ?? "Paciente";
                    feed.Add(new SmartNotificationItemDto
                    {
                        Type = "HomeCareDeparture",
                        Badge = "Home Care",
                        Title = $"Saída Home Care — {pName}",
                        Message = $"Sessão às {hc.Start:HH:mm} • Endereço: {hc.HomeCareAddress ?? "Ver ficha"}",
                        AppointmentId = hc.Id,
                        PatientId = hc.PatientId,
                        PatientName = pName,
                        WazeUrl = PetFlow.Shared.Utils.HomeCareHelper.BuildWazeUrl(hc.HomeCareAddress ?? ""),
                        GoogleMapsUrl = PetFlow.Shared.Utils.HomeCareHelper.BuildGoogleMapsUrl(hc.HomeCareAddress ?? ""),
                        ActionUrl = "/agenda"
                    });
                }
            }

            // 3. Aniversariantes do Dia
            if (pref.BirthdayEnabled)
            {
                var bdays = await _context.Patients.AsNoTracking()
                    .Where(p => p.Active && p.BirthDate.HasValue && p.BirthDate.Value.Month == today.Month && p.BirthDate.Value.Day == today.Day)
                    .Take(5)
                    .ToListAsync(ct);
                foreach (var p in bdays)
                {
                    feed.Add(new SmartNotificationItemDto
                    {
                        Type = "Birthday",
                        Badge = "Aniversário",
                        Title = $"🎂 Aniversariante do Dia: {p.FullName}",
                        Message = "Envie os parabéns pelo WhatsApp!",
                        PatientId = p.Id,
                        PatientName = p.FullName,
                        PatientPhone = p.Phone,
                        WhatsAppUrl = BuildWhatsAppUrl(p.Phone, $"Feliz aniversário, {p.FullName.Split(' ')[0]}! 🎉 Desejamos muita saúde, movimento e alegrias!"),
                        ActionUrl = $"/patients/{p.Id}"
                    });
                }
            }

            // 4. Pagamentos Pendentes ou Atrasados (somente se autorizado no Financeiro)
            if (pref.PaymentOverdueEnabled && canFinance)
            {
                var overdue = await _context.Payments.AsNoTracking().Include(p => p.Patient)
                    .Where(p => (p.Status == PetFlow.Domain.Enums.PaymentStatus.Overdue || (p.Status == PetFlow.Domain.Enums.PaymentStatus.Pending && p.DueDate.Date <= today)))
                    .OrderBy(p => p.DueDate)
                    .Take(4)
                    .ToListAsync(ct);
                foreach (var pay in overdue)
                {
                    var pName = pay.Patient?.FullName ?? "Paciente";
                    feed.Add(new SmartNotificationItemDto
                    {
                        Type = "PaymentOverdue",
                        Badge = pay.DueDate.Date < today ? "Atrasado" : "Vence Hoje",
                        Title = $"💰 Pagamento {(pay.DueDate.Date < today ? "Atrasado" : "Pendente")}: {pName}",
                        Message = $"Valor: R$ {pay.Amount:N2} • Vencimento: {pay.DueDate:dd/MM/yyyy}",
                        PatientId = pay.PatientId,
                        PatientName = pName,
                        PatientPhone = pay.Patient?.Phone,
                        WhatsAppUrl = BuildWhatsAppUrl(pay.Patient?.Phone, $"Olá {pName.Split(' ')[0]}! Passando para lembrar da parcela de R$ {pay.Amount:N2} com vencimento em {pay.DueDate:dd/MM/yyyy}."),
                        ActionUrl = "/finance"
                    });
                }
            }

            // 5. Renovação de Plano (≤ 2 sessões restantes ou vence em ≤ 5 dias)
            if (pref.PlanRenewalEnabled)
            {
                var renewing = await _context.PatientPlans.AsNoTracking().Include(pp => pp.Patient).Include(pp => pp.Plan)
                    .Where(pp => pp.Active && ((pp.TotalSessions > 0 && (pp.TotalSessions - pp.UsedSessions) <= 2) || (pp.EndDate.HasValue && pp.EndDate.Value <= today.AddDays(5))))
                    .Take(3)
                    .ToListAsync(ct);
                foreach (var pp in renewing)
                {
                    var pName = pp.Patient?.FullName ?? "Paciente";
                    var rem = Math.Max(0, (pp.TotalSessions ?? 0) - pp.UsedSessions);
                    feed.Add(new SmartNotificationItemDto
                    {
                        Type = "PlanRenewal",
                        Badge = "Renovação",
                        Title = $"🔄 Renovação de Plano: {pName}",
                        Message = $"{pp.Plan?.Name ?? "Plano"} • {rem} sessão(ões) restante(s)" + (pp.EndDate.HasValue ? $" • vence em {pp.EndDate:dd/MM}" : ""),
                        PatientId = pp.PatientId,
                        PatientName = pName,
                        WhatsAppUrl = BuildWhatsAppUrl(pp.Patient?.Phone, $"Olá {pName.Split(' ')[0]}! Seu plano está próximo da renovação. Vamos garantir seus próximos horários?"),
                        ActionUrl = $"/patients/{pp.PatientId}"
                    });
                }
            }

            // 6. Evolução Clínica Pendente (> 2h após atendimento concluído hoje sem evolução)
            if (pref.PendingEvolutionEnabled)
            {
                var completedToday = await _context.Appointments.AsNoTracking().Include(a => a.Patient)
                    .Where(a => a.Start >= today && a.End <= now.AddHours(-2) && a.Status == AppointmentStatus.Completed && (!filterOwn || a.ProfessionalId == userId))
                    .Take(5)
                    .ToListAsync(ct);
                if (completedToday.Count > 0)
                {
                    var pIds = completedToday.Select(a => a.PatientId).Distinct().ToList();
                    var evolvedToday = (await _context.Evolutions.AsNoTracking()
                        .Where(e => pIds.Contains(e.PatientId) && e.Date >= today)
                        .Select(e => e.PatientId).Distinct().ToListAsync(ct)).ToHashSet();

                    foreach (var a in completedToday.Where(x => !evolvedToday.Contains(x.PatientId)).Take(2))
                    {
                        feed.Add(new SmartNotificationItemDto
                        {
                            Type = "PendingEvolution",
                            Badge = "Evolução",
                            Title = $"📝 Evolução Pendente: {a.Patient?.FullName ?? "Paciente"}",
                            Message = $"Atendimento concluído às {a.End:HH:mm} ainda sem registro de evolução hoje.",
                            PatientId = a.PatientId,
                            PatientName = a.Patient?.FullName,
                            ActionUrl = $"/patients/{a.PatientId}"
                        });
                    }
                }
            }

            // 7. Risco de Abandono (ativos sem aula futura há > 14 dias)
            if (pref.ChurnRiskEnabled)
            {
                var futurePIds = (await _context.Appointments.AsNoTracking()
                    .Where(a => a.Start >= today && a.Status != AppointmentStatus.Canceled)
                    .Select(a => a.PatientId).Distinct().ToListAsync(ct)).ToHashSet();

                var inactiveCandidates = await _context.Patients.AsNoTracking()
                    .Where(p => p.Active && p.CreatedAt < today.AddDays(-14) && !futurePIds.Contains(p.Id))
                    .Take(2)
                    .ToListAsync(ct);

                foreach (var p in inactiveCandidates)
                {
                    feed.Add(new SmartNotificationItemDto
                    {
                        Type = "ChurnRisk",
                        Badge = "Reengajamento",
                        Title = $"⚠️ Risco de Abandono: {p.FullName}",
                        Message = "Paciente ativo sem próximo atendimento agendado há mais de 14 dias.",
                        PatientId = p.Id,
                        PatientName = p.FullName,
                        WhatsAppUrl = BuildWhatsAppUrl(p.Phone, $"Olá {p.FullName.Split(' ')[0]}! Sentimos sua falta por aqui. Que tal agendarmos seu retorno?"),
                        ActionUrl = $"/patients/{p.Id}"
                    });
                }
            }

            // 8. Contratos Aguardando Assinatura (> 48h)
            if (pref.PendingContractEnabled)
            {
                var pendingContracts = await _context.PatientContracts.AsNoTracking().Include(c => c.Patient)
                    .Where(c => c.Status == "Pending" && c.CreatedAt <= DateTime.UtcNow.AddHours(-48))
                    .Take(3)
                    .ToListAsync(ct);
                foreach (var c in pendingContracts)
                {
                    feed.Add(new SmartNotificationItemDto
                    {
                        Type = "PendingContract",
                        Badge = "Contrato",
                        Title = $"📄 Contrato Aguardando Assinatura: {c.Patient?.FullName ?? c.SignerName}",
                        Message = $"'{c.Title}' enviado há mais de 48h ainda não foi assinado.",
                        PatientId = c.PatientId,
                        ActionUrl = "/contracts"
                    });
                }
            }

            return Ok(feed);
        }

        private static string? BuildWhatsAppUrl(string? phone, string text)
        {
            var digits = new string((phone ?? "").Where(char.IsDigit).ToArray());
            if (digits.Length < 10) return null;
            if (!digits.StartsWith("55") && digits.Length <= 11) digits = "55" + digits;
            return $"https://api.whatsapp.com/send?phone={digits}&text={Uri.EscapeDataString(text)}";
        }

        private static AppNotificationDto MapToDto(AppNotification n) => new()
        {
            Id = n.Id,
            TargetUserId = n.TargetUserId,
            PatientId = n.PatientId,
            Channel = n.Channel,
            Category = n.Category,
            Title = n.Title,
            Message = n.Message,
            ActionUrl = n.ActionUrl,
            Status = n.Status,
            ErrorMessage = n.ErrorMessage,
            ReadAt = n.ReadAt,
            CreatedAt = n.CreatedAt
        };
    }
}
