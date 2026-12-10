using System.ComponentModel;
using System.Globalization;
using System.Text.Json;
using Google.GenAI;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.AI;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Appointments;
using PetFlow.Shared.DTOs.Copilot;
using PetFlow.Shared.DTOs.Evolutions;
using PetFlow.Shared.DTOs.Patients;
using PetFlow.Shared.Utils;

namespace PetFlow.Infrastructure.Services
{
    public class MeufisioCopilotService : ICopilotService
    {
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService _currentUser;
        private readonly IAppointmentService _appointmentService;
        private readonly IPatientService _patientService;
        private readonly IEvolutionService _evolutionService;
        private readonly IPaymentService _paymentService;
        private readonly IAuditLogService _auditLogService;
        private readonly IConfiguration _configuration;
        private readonly ILogger<MeufisioCopilotService> _logger;
        private readonly IChatClient? _injectedChatClient;

        private const string BaseSystemPrompt =
            "Você é a SecretarIA, assistente inteligente e guia oficial do PetFlow (Adaptive Clinical OS para clínicas e estúdios de Pilates, Fisioterapia e Home Care).\n" +
            "Responda sempre em português do Brasil, de forma prestativa, objetiva, calorosa e com Markdown elegante.\n\n" +
            "VOCÊ É ESPECIALISTA NO FUNCIONAMENTO DO STUDIOFLOW E TIRA DÚVIDAS DE USO:\n" +
            "- Agenda (/agenda): Possui visão Semana (Seg-Dom), Dia, Mês e a inovadora 'Visão de Balcão' (colunas por profissional lado a lado). Permite copiar/colar aulas (Ctrl+C / Ctrl+V), arrastar consultas (segurar 250ms) e desfazer (Ctrl+Z). Status: Agendado, Confirmado, Em Sessão, Concluído, Falta (desconta sessão), Não Concluído (preserva crédito) e Reagendado.\n" +
            "- Ficha do Paciente (/patients): Contém abas fixas no topo: 1. Dados Cadastrais, 2. Anamnese (com botão de sincronizar cadastro), 3. Evoluções (com botão '🎙️ Ditar por Voz' de 2min e 'Relatório Família (IA)' para WhatsApp), 4. Planos & Sessões, 5. Contratos assinados.\n" +
            "- Financeiro (/finance): Abas: Planos (mensalidades e pacotes com vigência inteligente), Recebimentos do Mês (permite editar vencimento, forma de pagamento e data de pagamento atrasado de quem pagou fora da data), PDV / Nova Venda (venda rápida de aulas avulsas ou produtos) e Estoque (ajuste rápido +1/-1 e alerta de reposição).\n" +
            "- Operações & Comissões (/operations): Configuração de percentual ou valor fixo por profissional, catálogo de serviços, clínicas parceiras e relatório de fechamento de comissões com exportação CSV.\n" +
            "- Contratos (/contracts): 4 templates nativos (Pilates, Fisioterapia, Home Care, Serviços Gerais), link público compartilhável por WhatsApp e assinatura touch na tela com hash SHA-256 e download em PDF.\n" +
            "- Eventos (/events): Gestão de workshops e cursos com controle de vagas e inscrições pagas.\n" +
            "- PWA / Celular: O PetFlow pode ser instalado como aplicativo nativo no iPhone e Android via botão 'Instalar App' no menu lateral ou navegador.\n" +
            "- SecretarIA (/secretaria): Funciona em drawer lateral no desktop (Ctrl+K) ou tela cheia mobile-first. Permite ditar por voz, fotografar laudos/exames para resumir no prontuário ou enviar fotos de comprovante PIX para dar baixa automática na mensalidade.\n\n" +
            "REGRAS ÉTICAS, DE ESCOPO E SEGURANÇA INVIOLÁVEIS:\n" +
            "1) Você NUNCA emite diagnósticos médicos ou fisioterapêuticos definitivos e não substitui o julgamento clínico do profissional (COFFITO/CREF). Todo texto clínico gerado é um rascunho para validação do fisioterapeuta.\n" +
            "2) NUNCA invente dados de pacientes, horários ou valores; use sempre as ferramentas disponíveis e respeite rigorosamente o perfil e as permissões do usuário logado.\n" +
            "3) Para ações de escrita (agendar, remarcar), use sempre as ferramentas propose_* que geram um card de confirmação humana para o usuário aprovar em 1 clique.\n" +
            "4) ESCOPO ESTRITO (P4): Você NUNCA gera, corrige ou explica código de programação em nenhuma linguagem (C#, Python, JavaScript, SQL, HTML, etc.) e NUNCA responde assuntos fora da gestão da clínica/estúdio e do PetFlow. Se o usuário pedir código ou assunto alheio ao sistema, recuse educadamente.\n" +
            "5) Use sempre português do Brasil claro, chamando o usuário logado pelo primeiro nome quando apropriado.";

        public MeufisioCopilotService(
            IPetFlowDbContext context,
            ICurrentUserService currentUser,
            IAppointmentService appointmentService,
            IPatientService patientService,
            IEvolutionService evolutionService,
            IPaymentService paymentService,
            IAuditLogService auditLogService,
            IConfiguration configuration,
            ILogger<MeufisioCopilotService> logger,
            IChatClient? injectedChatClient = null)
        {
            _context = context;
            _currentUser = currentUser;
            _appointmentService = appointmentService;
            _patientService = patientService;
            _evolutionService = evolutionService;
            _paymentService = paymentService;
            _auditLogService = auditLogService;
            _configuration = configuration;
            _logger = logger;
            _injectedChatClient = injectedChatClient;
        }

        private string GetModelName() => new AI.AiProviderCascadeFactory(_configuration, _injectedChatClient).GetModelName();

        private string? GetApiKey() => new AI.AiProviderCascadeFactory(_configuration, _injectedChatClient).GetGeminiApiKey();

        private List<(string Provider, string Model, Func<bool, IChatClient?> ClientFactory)> GetProviderCascade() =>
            new AI.AiProviderCascadeFactory(_configuration, _injectedChatClient).BuildTextCascade();

        private IChatClient? CreateChatClient(bool withFunctionInvocation) =>
            new AI.AiProviderCascadeFactory(_configuration, _injectedChatClient).CreatePrimaryClient(withFunctionInvocation);

        private async Task<(bool Allowed, CopilotChatResponseDto? BlockedResponse, int Used, int Limit)> CheckQuotaAsync(CancellationToken ct)
        {
            var tenantId = _currentUser.TenantId;
            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == tenantId, ct);
            if (tenant == null)
            {
                return (false, new CopilotChatResponseDto
                {
                    ReplyText = "Clínica não identificada na sessão atual.",
                    IsAiDisabled = true
                }, 0, 0);
            }

            var limit = AiGovernanceHelper.ResolveEffectiveMonthlyLimit(tenant.SubscriptionPlan, tenant.MonthlyAiCreditsLimit);
            var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            // P4 / TH2-23: Automações diretas (0 tokens) não consomem créditos mensais de IA
            var used = await _context.AiUsageLogs.CountAsync(l => l.CreatedAt >= monthStart && l.Success && !l.FeatureType.StartsWith("Automacao:"), ct);

            if (!tenant.IsAiEnabled)
            {
                return (false, new CopilotChatResponseDto
                {
                    ReplyText = "A **SecretarIA** está temporariamente desativada para esta clínica. Um administrador pode reativá-la em **Governança de IA**.",
                    IsAiDisabled = true,
                    UsedMonthlyQuota = used,
                    MonthlyQuotaLimit = limit
                }, used, limit);
            }

            if (used >= limit)
            {
                return (false, new CopilotChatResponseDto
                {
                    ReplyText = $"Você atingiu **100% da cota mensal de IA** ({used}/{limit} créditos do plano **{tenant.SubscriptionPlan}**). Fale com o suporte ou faça upgrade do plano para continuar usando a SecretarIA neste mês.",
                    QuotaExceeded = true,
                    UsedMonthlyQuota = used,
                    MonthlyQuotaLimit = limit
                }, used, limit);
            }

            return (true, null, used, limit);
        }

        private async Task RecordUsageAsync(string featureType, UsageDetails? usage, bool success, CancellationToken ct)
        {
            var model = GetModelName();
            var inputTokens = (int)(usage?.InputTokenCount ?? 0);
            var outputTokens = (int)(usage?.OutputTokenCount ?? 0);

            _context.AiUsageLogs.Add(new AiUsageLog
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUser.TenantId,
                UserId = _currentUser.UserId ?? "unknown",
                FeatureType = featureType,
                ModelName = model,
                InputTokens = inputTokens,
                OutputTokens = outputTokens,
                EstimatedCostUsd = AiGovernanceHelper.EstimateCostUsd(inputTokens, outputTokens, model),
                Success = success,
                CreatedAt = DateTime.UtcNow
            });

            await _context.SaveChangesAsync(ct);
        }

        private sealed record CopilotUserContext(string UserName, string FirstName, bool CanViewFinance, bool RestrictToOwnPatients);

        private async Task<CopilotUserContext> ResolveUserAccessContextAsync(CancellationToken ct)
        {
            var userId = _currentUser.UserId;
            if (string.IsNullOrWhiteSpace(userId))
                return new CopilotUserContext("Profissional", "Profissional", true, false);

            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == userId, ct);
            var fullName = !string.IsNullOrWhiteSpace(user?.FullName) ? user!.FullName : "Profissional";
            var firstName = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "Profissional";

            var role = _currentUser.Role ?? "";
            var isAdmin = role.Equals("Admin", StringComparison.OrdinalIgnoreCase) || role.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase);
            var isSecretary = role.Equals("Secretary", StringComparison.OrdinalIgnoreCase);

            var allowedModules = PetFlow.Shared.Constants.StudioModules.ParseAllowedModules(
                user?.AllowedModules,
                string.IsNullOrWhiteSpace(role) ? Array.Empty<string>() : new[] { role });

            var canFinance = isAdmin || allowedModules.Contains(PetFlow.Shared.Constants.StudioModules.Finance, StringComparer.OrdinalIgnoreCase);
            var restrictOwn = (user?.RestrictToOwnPatients ?? false) && !isAdmin && !isSecretary;

            return new CopilotUserContext(fullName, firstName, canFinance, restrictOwn);
        }

        private static bool IsCodeGenerationRequest(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            var lower = text.ToLowerInvariant();
            string[] codeTriggers = new[]
            {
                "escreva um código", "crie um código", "gere um código", "código em python", "código em c#",
                "código em javascript", "código sql", "select * from", "drop table", "script em python",
                "programa em ", "função em javascript", "função em python", "função em c#", "código html",
                "```python", "```csharp", "```javascript", "```sql", "write code", "generate code"
            };
            return codeTriggers.Any(t => lower.Contains(t));
        }

        private async Task RecordAutomationLogAsync(string automationKey, CancellationToken ct)
        {
            _context.AiUsageLogs.Add(new AiUsageLog
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUser.TenantId,
                UserId = _currentUser.UserId ?? "unknown",
                FeatureType = $"Automacao:{automationKey}",
                ModelName = "AutomacaoDireta (0 tokens)",
                InputTokens = 0,
                OutputTokens = 0,
                EstimatedCostUsd = 0m,
                Success = true,
                CreatedAt = DateTime.UtcNow
            });
            await _context.SaveChangesAsync(ct);
        }

        private async Task<CopilotChatResponseDto?> TryRunDirectAutomationAsync(
            CopilotChatRequestDto request, CopilotUserContext userCtx, int used, int limit, CancellationToken ct)
        {
            var key = request.QuickAutomationKey?.Trim().ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(key) && !string.IsNullOrWhiteSpace(request.Message))
            {
                var m = request.Message.Trim().ToLowerInvariant();
                if (m is "qual é a minha agenda de hoje?" or "qual é minha agenda de hoje?" or "agenda de hoje")
                    key = "today_schedule";
                else if (m is "próximo atendimento" or "proximo atendimento" or "próximo paciente")
                    key = "next_appointment";
                else if (m is "quais pagamentos estão pendentes neste mês?" or "quais pagamentos estão pendentes ou atrasados neste mês?" or "pendentes do mês")
                    key = "pending_payments";
                else if (m is "quais pacientes aniversariam hoje ou nesta semana?" or "aniversariantes")
                    key = "birthdays";
                else if (m is "liste os tipos de serviço cadastrados na clínica." or "liste os serviços e planos cadastrados." or "serviços")
                    key = "service_types";
                else if (m is "resumo do dia" or "resumo rápido do dia")
                    key = "day_summary";
                else if (m is "pacientes sem agendamento" or "risco de abandono")
                    key = "churn_radar";
            }

            if (string.IsNullOrWhiteSpace(key)) return null;

            string reply;
            var today = DateTime.Today;
            var profFilter = userCtx.RestrictToOwnPatients ? _currentUser.UserId : null;

            switch (key)
            {
                case "today_schedule":
                {
                    var appts = await _appointmentService.GetByDateRangeAsync(today, today.AddDays(1), profFilter, ct) ?? new List<AppointmentDto>();
                    var active = appts.Where(a => a.Status != AppointmentStatus.Canceled).OrderBy(a => a.Start).ToList();
                    if (active.Count == 0)
                    {
                        reply = $"Olá, **{userCtx.FirstName}**! Você não possui atendimentos marcados para hoje ({today:dd/MM/yyyy}).";
                    }
                    else
                    {
                        var lines = active.Select(a =>
                            $"- **{a.Start:HH:mm}–{a.End:HH:mm}** • {a.PatientName} ({a.ServiceTypeName ?? (a.IsHomeCare ? "Home Care" : "Sessão")})" +
                            (a.IsHomeCare && !string.IsNullOrWhiteSpace(a.HomeCareAddress) ? $" — 📍 {a.HomeCareAddress}" : ""));
                        reply = $"Olá, **{userCtx.FirstName}**! Sua agenda de hoje ({today:dd/MM/yyyy}) tem **{active.Count} atendimento(s)**:\n\n" + string.Join("\n", lines);
                    }
                    break;
                }
                case "next_appointment":
                {
                    var appts = await _appointmentService.GetByDateRangeAsync(today, today.AddDays(1), profFilter, ct) ?? new List<AppointmentDto>();
                    var next = appts.Where(a => a.Start >= DateTime.Now.AddMinutes(-15) && a.Status != AppointmentStatus.Canceled && a.Status != AppointmentStatus.Completed)
                        .OrderBy(a => a.Start).FirstOrDefault();
                    if (next == null)
                    {
                        reply = $"Olá, **{userCtx.FirstName}**! Não há mais atendimentos pendentes hoje.";
                    }
                    else
                    {
                        reply = $"Olá, **{userCtx.FirstName}**! Seu próximo atendimento é **{next.PatientName}** às **{next.Start:HH:mm}**.";
                        if (next.IsHomeCare && !string.IsNullOrWhiteSpace(next.HomeCareAddress))
                        {
                            var waze = HomeCareHelper.BuildWazeUrl(next.HomeCareAddress);
                            var maps = HomeCareHelper.BuildGoogleMapsUrl(next.HomeCareAddress);
                            reply += $"\n\n📍 **Home Care:** {next.HomeCareAddress}\n- [Abrir no Waze]({waze})\n- [Abrir no Google Maps]({maps})";
                        }
                    }
                    break;
                }
                case "pending_payments":
                {
                    if (!userCtx.CanViewFinance)
                    {
                        reply = $"Olá, **{userCtx.FirstName}**! Seu perfil não possui autorização para consultar dados financeiros.";
                        break;
                    }
                    var pending = (await _paymentService.GetPendingPaymentsAsync(today)) ?? new();
                    if (pending.Count == 0)
                    {
                        reply = $"Ótima notícia, **{userCtx.FirstName}**! Não há pagamentos pendentes neste mês.";
                    }
                    else
                    {
                        var total = pending.Sum(x => x.Amount);
                        var lines = pending.Take(12).Select(p => $"- **{p.PatientName}** • R$ {p.Amount:N2} • vence em {p.DueDate:dd/MM/yyyy}");
                        reply = $"Olá, **{userCtx.FirstName}**! Encontrei **{pending.Count} parcela(s) em aberto** totalizando **R$ {total:N2}**:\n\n" + string.Join("\n", lines);
                    }
                    break;
                }
                case "birthdays":
                {
                    var allPatients = await _patientService.GetPatientsAsync(ct) ?? new List<PatientDto>();
                    var bdays = allPatients.Where(p => p.Active && p.BirthDate.HasValue && p.BirthDate.Value.Month == today.Month && Math.Abs(p.BirthDate.Value.Day - today.Day) <= 7)
                        .OrderBy(p => p.BirthDate!.Value.Day).ToList();
                    reply = bdays.Count == 0
                        ? $"Olá, **{userCtx.FirstName}**! Nenhum paciente faz aniversário nesta semana."
                        : $"🎂 **Aniversariantes da semana ({bdays.Count}):**\n\n" + string.Join("\n", bdays.Select(p => $"- **{p.FullName}** — dia {p.BirthDate:dd/MM}"));
                    break;
                }
                case "service_types":
                {
                    var types = await _context.ServiceTypes.AsNoTracking().Where(s => s.Active).OrderBy(s => s.Name).ToListAsync(ct);
                    reply = types.Count == 0
                        ? $"Olá, **{userCtx.FirstName}**! Ainda não há tipos de serviço cadastrados em Operações."
                        : $"🩺 **Tipos de Serviço Ativos ({types.Count}):**\n\n" + string.Join("\n", types.Select(s => $"- **{s.Name}** ({s.DefaultDurationMinutes} min)" + (s.IsHomeCareDefault ? " • Home Care" : "")));
                    break;
                }
                case "day_summary":
                {
                    var appts = await _appointmentService.GetByDateRangeAsync(today, today.AddDays(1), profFilter, ct) ?? new List<AppointmentDto>();
                    var total = appts.Count(a => a.Status != AppointmentStatus.Canceled);
                    var done = appts.Count(a => a.Status == AppointmentStatus.Completed);
                    var absent = appts.Count(a => a.Status == AppointmentStatus.Absent);
                    var hc = appts.Count(a => a.IsHomeCare && a.Status != AppointmentStatus.Canceled);
                    reply = $"📊 **Resumo Rápido de Hoje ({today:dd/MM/yyyy}) — {userCtx.FirstName}:**\n- Previstos: **{total}**\n- Concluídos: **{done}**\n- Faltas: **{absent}**\n- Rotas Home Care: **{hc}**";
                    break;
                }
                case "churn_radar":
                {
                    var allPatients = await _patientService.GetPatientsAsync(ct) ?? new List<PatientDto>();
                    var without = allPatients.Where(p => p.Active && !p.NextAppointment.HasValue).Take(10).ToList();
                    reply = without.Count == 0
                        ? $"Excelente, **{userCtx.FirstName}**! Todos os pacientes ativos possuem próximo atendimento agendado."
                        : $"⚠️ **Pacientes ativos sem próximo agendamento ({without.Count} exibidos):**\n\n" + string.Join("\n", without.Select(p => $"- **{p.FullName}** ({p.Phone})"));
                    break;
                }
                default:
                    return null;
            }

            await RecordAutomationLogAsync(key, ct);
            return new CopilotChatResponseDto
            {
                ReplyText = reply,
                UsedMonthlyQuota = used,
                MonthlyQuotaLimit = limit,
                IsAutomation = true,
                ExecutionOrigin = "Automacao",
                ProviderUsed = "Automação Direta (0 tokens)"
            };
        }

        // =========================================================================
        // AI-01: CHAT MULTIMODAL COM FUNCTION CALLING TIPADO (ZERO TEXT-TO-SQL)
        // =========================================================================

        public async Task<CopilotChatResponseDto> ChatAsync(CopilotChatRequestDto request, CancellationToken ct = default)
        {
            var userCtx = await ResolveUserAccessContextAsync(ct);
            var (allowed, blocked, used, limit) = await CheckQuotaAsync(ct);

            // P4 / TH2-23: Chips explícitos de Automação Direta (0 créditos) funcionam mesmo sem cota de IA
            if (!string.IsNullOrWhiteSpace(request.QuickAutomationKey))
            {
                var explicitAuto = await TryRunDirectAutomationAsync(request, userCtx, used, limit, ct);
                if (explicitAuto != null) return explicitAuto;
            }

            // P4 / TH2-23: Bloqueio imediato de código de programação (0 tokens gastos)
            if (IsCodeGenerationRequest(request.Message))
            {
                return new CopilotChatResponseDto
                {
                    ReplyText = $"Olá, **{userCtx.FirstName}**! Eu sou a **SecretarIA**, exclusiva para a gestão da sua clínica no PetFlow (agenda, pacientes, evoluções, financeiro autorizado e automações). Não realizo geração ou explicação de código de programação.",
                    UsedMonthlyQuota = used,
                    MonthlyQuotaLimit = limit,
                    IsAutomation = true,
                    ExecutionOrigin = "Automacao",
                    ProviderUsed = "Filtro de Escopo (0 tokens)"
                };
            }

            if (!allowed && blocked != null) return blocked;

            // P4 / TH2-23: Intercepta perguntas comuns de rotina para resolver sem gastar tokens de IA
            var directResponse = await TryRunDirectAutomationAsync(request, userCtx, used, limit, ct);
            if (directResponse != null)
            {
                return directResponse;
            }

            var cascade = GetProviderCascade();
            if (_injectedChatClient != null)
            {
                cascade = new List<(string Provider, string Model, Func<bool, IChatClient?> ClientFactory)>
                {
                    ("InjectedClient", "mock", withFunc => withFunc ? new ChatClientBuilder(_injectedChatClient).UseFunctionInvocation().Build() : _injectedChatClient)
                };
            }

            if (cascade.Count == 0)
            {
                return new CopilotChatResponseDto
                {
                    ReplyText = "⚙️ **Nenhuma chave de API de IA configurada.** Defina sua chave em Governança de IA para ativar a SecretarIA.",
                    UsedMonthlyQuota = used,
                    MonthlyQuotaLimit = limit
                };
            }

            var proposedCards = new List<CopilotActionCardDto>();
            var useTools = !request.SkipTools;
            var tools = useTools ? BuildTypedTools(proposedCards, userCtx, ct) : null;

            var systemPrompt = request.SkipTools
                ? $"Você é a SecretarIA do PetFlow atendendo {userCtx.FirstName}. Responda em português do Brasil claro, acolhedor e objetivo, sem termos técnicos em inglês e sem gerar código de programação."
                : BuildContextSystemPrompt(request.CurrentRoute, request.ActivePatientId, userCtx);

            var messages = new List<ChatMessage>
            {
                new(ChatRole.System, systemPrompt)
            };

            var maxHistory = _configuration.GetValue<int?>("AiCopilot:MaxHistoryMessages") ?? 6;
            foreach (var h in request.History.TakeLast(maxHistory))
            {
                var role = h.Role.Equals("assistant", StringComparison.OrdinalIgnoreCase) ? ChatRole.Assistant : ChatRole.User;
                messages.Add(new ChatMessage(role, AiGovernanceHelper.RedactSensitivePii(h.Content)));
            }

            messages.Add(new ChatMessage(ChatRole.User, AiGovernanceHelper.RedactSensitivePii(request.Message ?? "")));

            Exception? lastException = null;
            var perProviderTimeout = TimeSpan.FromSeconds(request.SkipTools ? 16 : 22);

            foreach (var entry in cascade)
            {
                try
                {
                    var chatClient = entry.ClientFactory(useTools);
                    if (chatClient == null) continue;

                    using var providerCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    providerCts.CancelAfter(perProviderTimeout);

                    _logger.LogInformation("[SecretarIA Cascade] Tentando provedor '{Provider}' (Modelo: '{Model}', SkipTools: {SkipTools})", entry.Provider, entry.Model, request.SkipTools);
                    var options = useTools ? new ChatOptions { Tools = tools } : new ChatOptions { MaxOutputTokens = 700 };
                    var response = await chatClient.GetResponseAsync(messages, options, providerCts.Token);
                    await RecordUsageAsync(request.SkipTools ? "FamilyReport" : "ChatText", response.Usage, true, ct);

                    return new CopilotChatResponseDto
                    {
                        ReplyText = string.IsNullOrWhiteSpace(response.Text) ? "Pronto! Confira as informações abaixo." : response.Text,
                        ActionCards = proposedCards,
                        UsedMonthlyQuota = used + 1,
                        MonthlyQuotaLimit = limit,
                        IsAutomation = false,
                        ExecutionOrigin = "IA",
                        ProviderUsed = entry.Provider
                    };
                }
                catch (OperationCanceledException) when (!ct.IsCancellationRequested)
                {
                    _logger.LogWarning("[SecretarIA Cascade] Provedor '{Provider}' excedeu {Sec}s. Alternando para o próximo.", entry.Provider, perProviderTimeout.TotalSeconds);
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    _logger.LogWarning(ex, "[SecretarIA Cascade] Falha ou limite no provedor '{Provider}'. Alternando para o próximo modelo.", entry.Provider);
                }
            }

            _logger.LogError(lastException, "Erro ao processar chat do meufis.io Copilot em todos os provedores da cascata.");
            await RecordUsageAsync("ChatText", null, false, ct);
            return new CopilotChatResponseDto
            {
                ReplyText = "Desculpe, ocorreu uma instabilidade ao consultar os modelos de IA disponíveis. Tente novamente em instantes.",
                UsedMonthlyQuota = used,
                MonthlyQuotaLimit = limit
            };
        }

        private string BuildContextSystemPrompt(string? currentRoute, Guid? activePatientId, CopilotUserContext userCtx)
        {
            var ctx = $"{BaseSystemPrompt}\n" +
                      $"Usuário logado: {userCtx.UserName} (chame-o de {userCtx.FirstName}).\n" +
                      $"Permissão financeira: {(userCtx.CanViewFinance ? "SIM" : "NÃO — proibido informar valores, receitas ou pendências financeiras")}.\n" +
                      $"Escopo de pacientes: {(userCtx.RestrictToOwnPatients ? "RESTRITO aos próprios pacientes do profissional" : "Geral da clínica")}.\n" +
                      $"Data/Hora local de referência: {DateTime.Now:yyyy-MM-dd HH:mm} ({DateTime.Now:dddd}).";
            if (!string.IsNullOrWhiteSpace(currentRoute))
                ctx += $"\nTela atual do usuário: `{currentRoute}`.";
            if (activePatientId.HasValue && activePatientId.Value != Guid.Empty)
                ctx += $"\nPaciente selecionado na tela (ActivePatientId): `{activePatientId.Value}`.";
            return ctx;
        }

        private IList<AITool> BuildTypedTools(List<CopilotActionCardDto> proposedCards, CopilotUserContext userCtx, CancellationToken ct)
        {
            var tools = new List<AITool>
            {
                AIFunctionFactory.Create(
                    async ([Description("Data no formato yyyy-MM-dd (opcional, padrão hoje)")] string? dateIso) =>
                    {
                        var date = DateTime.TryParse(dateIso, out var d) ? d.Date : DateTime.Today;
                        var profFilter = userCtx.RestrictToOwnPatients ? _currentUser.UserId : null;
                        var appts = await _appointmentService.GetByDateRangeAsync(date, date.AddDays(1), profFilter, ct);
                        var sanitized = appts.OrderBy(a => a.Start).Select(a => new
                        {
                            a.Id,
                            Start = a.Start.ToString("HH:mm"),
                            End = a.End.ToString("HH:mm"),
                            PatientFirstName = AiGovernanceHelper.GetFirstNameOnly(a.PatientName),
                            Status = a.Status.ToString(),
                            Professional = AiGovernanceHelper.GetFirstNameOnly(a.ProfessionalName),
                            Service = a.ServiceTypeName ?? (a.IsHomeCare ? "Home Care" : "Padrão"),
                            a.IsHomeCare
                        }).ToList();

                        return JsonSerializer.Serialize(new { Date = date.ToString("yyyy-MM-dd"), Count = sanitized.Count, Appointments = sanitized });
                    },
                    name: "get_today_schedule",
                    description: "Consulta a agenda de atendimentos de uma data específica (padrão hoje)."),

                AIFunctionFactory.Create(
                    async ([Description("Nome ou parte do nome do paciente")] string query) =>
                    {
                        var all = await _patientService.GetPatientsAsync(ct);
                        var q = (query ?? "").Trim();
                        var matches = all
                            .Where(p => p.FullName.Contains(q, StringComparison.OrdinalIgnoreCase)
                                     || (p.Nickname != null && p.Nickname.Contains(q, StringComparison.OrdinalIgnoreCase)))
                            .Take(8)
                            .Select(p => new
                            {
                                p.Id,
                                FirstName = AiGovernanceHelper.GetFirstNameOnly(p.FullName),
                                Age = AiGovernanceHelper.CalculateAge(p.BirthDate),
                                p.Active,
                                ActivePlans = p.ActivePlanNames,
                                NextAppointment = p.NextAppointment?.ToString("yyyy-MM-dd HH:mm"),
                                AttendanceRate = p.AttendanceSummary?.AttendanceRate ?? 100,
                                TotalCompleted = p.AttendanceSummary?.TotalCompleted ?? 0,
                                TotalAbsent = p.AttendanceSummary?.TotalAbsent ?? 0,
                                PartnerClinic = p.PartnerClinicName
                            }).ToList();

                        return JsonSerializer.Serialize(matches);
                    },
                    name: "search_patient_info",
                    description: "Busca pacientes pelo nome e retorna resumo seguro (LGPD), plano ativo, assiduidade e próxima consulta."),

                AIFunctionFactory.Create(
                    async () =>
                    {
                        if (!userCtx.CanViewFinance)
                        {
                            return JsonSerializer.Serialize(new { Error = "Acesso negado: o perfil logado não possui autorização para consultar dados financeiros." });
                        }
                        var pending = await _paymentService.GetPendingPaymentsAsync(DateTime.Today);
                        var list = pending.Take(20).Select(p => new
                        {
                            p.Id,
                            PatientFirstName = AiGovernanceHelper.GetFirstNameOnly(p.PatientName),
                            p.Amount,
                            DueDate = p.DueDate.ToString("yyyy-MM-dd"),
                            p.Status,
                            p.Description
                        }).ToList();
                        return JsonSerializer.Serialize(new { Count = list.Count, TotalAmount = list.Sum(x => x.Amount), Items = list });
                    },
                    name: "get_pending_payments_month",
                    description: "Lista pagamentos pendentes ou atrasados do mês atual (requer permissão financeira)."),

                AIFunctionFactory.Create(
                    async () =>
                    {
                        var types = await _context.ServiceTypes.Where(s => s.Active).OrderBy(s => s.Name)
                            .Select(s => new { s.Id, s.Name, s.DefaultDurationMinutes, s.DefaultPrice, s.IsHomeCareDefault })
                            .ToListAsync(ct);
                        return JsonSerializer.Serialize(types);
                    },
                    name: "get_service_types",
                    description: "Lista os tipos de atendimento/serviço cadastrados na clínica (Fisioterapia, Pilates, Home Care, etc.)."),

                AIFunctionFactory.Create(
                    async (
                        [Description("ID (Guid) do paciente")] string patientId,
                        [Description("Data e hora de início no formato yyyy-MM-ddTHH:mm")] string startIso,
                        [Description("Duração em minutos (padrão 60)")] int durationMinutes = 60,
                        [Description("ID opcional do tipo de serviço")] string? serviceTypeId = null,
                        [Description("Se é atendimento domiciliar")] bool isHomeCare = false,
                        [Description("Observações opcionais")] string? notes = null) =>
                    {
                        if (!Guid.TryParse(patientId, out var pGuid))
                            return "Erro: patientId inválido.";
                        if (!DateTime.TryParse(startIso, out var start))
                            return "Erro: startIso inválido.";

                        var patient = await _context.Patients.FirstOrDefaultAsync(p => p.Id == pGuid, ct);
                        if (patient == null) return "Erro: paciente não encontrado.";

                        var end = start.AddMinutes(Math.Clamp(durationMinutes, 15, 240));
                        Guid? stGuid = Guid.TryParse(serviceTypeId, out var parsedSt) ? parsedSt : null;

                        var conflicts = await _context.Appointments
                            .CountAsync(a => a.Status != AppointmentStatus.Canceled && a.Start < end && a.End > start, ct);

                        var payload = new CreateAppointmentDto
                        {
                            PatientId = pGuid,
                            ProfessionalId = _currentUser.UserId,
                            Start = start,
                            End = end,
                            ServiceTypeId = stGuid,
                            IsHomeCare = isHomeCare,
                            Notes = notes
                        };

                        proposedCards.Add(new CopilotActionCardDto
                        {
                            ActionType = "CreateAppointment",
                            Title = $"Agendar {AiGovernanceHelper.GetFirstNameOnly(patient.FullName)}",
                            Subtitle = $"{start:dd/MM/yyyy HH:mm} às {end:HH:mm}" + (conflicts > 0 ? $" (⚠️ {conflicts} outro(s) no horário)" : " (Horário livre)"),
                            PayloadJson = JsonSerializer.Serialize(payload)
                        });

                        return "Card de confirmação de agendamento gerado com sucesso para aprovação do fisioterapeuta.";
                    },
                    name: "propose_create_appointment",
                    description: "Propõe a criação de um novo agendamento gerando um card de confirmação humana (não grava sem aprovação)."),

                AIFunctionFactory.Create(
                    async (
                        [Description("ID (Guid) do agendamento existente")] string appointmentId,
                        [Description("Nova data e hora no formato yyyy-MM-ddTHH:mm")] string newStartIso,
                        [Description("Motivo opcional")] string? reason = null) =>
                    {
                        if (!Guid.TryParse(appointmentId, out var aGuid))
                            return "Erro: appointmentId inválido.";
                        if (!DateTime.TryParse(newStartIso, out var newStart))
                            return "Erro: newStartIso inválido.";

                        var appt = await _context.Appointments.Include(a => a.Patient).FirstOrDefaultAsync(a => a.Id == aGuid, ct);
                        if (appt == null) return "Erro: agendamento não encontrado.";

                        var duration = appt.End - appt.Start;
                        var newEnd = newStart.Add(duration.TotalMinutes >= 15 ? duration : TimeSpan.FromHours(1));

                        var payload = new
                        {
                            AppointmentId = aGuid,
                            NewStart = newStart,
                            NewEnd = newEnd,
                            Reason = reason ?? "Remarcado via SecretarIA"
                        };

                        proposedCards.Add(new CopilotActionCardDto
                        {
                            ActionType = "RescheduleAppointment",
                            Title = $"Remarcar {AiGovernanceHelper.GetFirstNameOnly(appt.Patient?.FullName)}",
                            Subtitle = $"De {appt.Start:dd/MM HH:mm} para {newStart:dd/MM/yyyy HH:mm}",
                            PayloadJson = JsonSerializer.Serialize(payload)
                        });

                        return "Card de confirmação de reagendamento gerado para aprovação do fisioterapeuta.";
                    },
                    name: "propose_reschedule_appointment",
                    description: "Propõe o reagendamento de uma consulta existente gerando um card de confirmação humana.")
            };
            return tools;
        }

        // =========================================================================
        // AI-02: EVOLUÇÃO CLÍNICA POR VOZ & BRIEFING PRÉ-AULA
        // =========================================================================

        public async Task<CopilotChatResponseDto> ProcessVoiceEvolutionAsync(
            byte[] audioBytes, string contentType, Guid? activePatientId, string? extraContext, CancellationToken ct = default)
        {
            var (allowed, blocked, used, limit) = await CheckQuotaAsync(ct);
            if (!allowed && blocked != null) return blocked;

            var audioClients = new AI.AiProviderCascadeFactory(_configuration, _injectedChatClient).BuildAudioMultimodalCascade();

            if (audioClients.Count == 0)
            {
                return new CopilotChatResponseDto
                {
                    ReplyText = "⚙️ Chave de API de IA (`AiCopilot:ApiKey`) não configurada para transcrição de voz.",
                    UsedMonthlyQuota = used,
                    MonthlyQuotaLimit = limit
                };
            }

            string patientFirstName = "Paciente";
            if (activePatientId.HasValue && activePatientId.Value != Guid.Empty)
            {
                var p = await _context.Patients.FirstOrDefaultAsync(x => x.Id == activePatientId.Value, ct);
                if (p != null) patientFirstName = AiGovernanceHelper.GetFirstNameOnly(p.FullName);
            }

            var prompt =
                $"Transcreva o áudio ditado pelo fisioterapeuta sobre o atendimento de {patientFirstName} e devolva APENAS um JSON válido com as chaves:\n" +
                "{ \"transcription\": \"texto transcrito fiel\", \"clinicalEvolution\": \"evolução estruturada em Markdown com os 3 tópicos: **Exercícios / Aparelhos Utilizados**, **Conduta e Resposta do Paciente** e **Observações para a Próxima Sessão**\" }.\n" +
                (string.IsNullOrWhiteSpace(extraContext) ? "" : $"Contexto adicional: {AiGovernanceHelper.RedactSensitivePii(extraContext)}");

            var msg = new ChatMessage(ChatRole.User, new List<AIContent>
            {
                new TextContent(prompt),
                new DataContent(audioBytes, string.IsNullOrWhiteSpace(contentType) ? "audio/webm" : contentType)
            });

            Exception? lastException = null;
            foreach (var (modelName, audioClient) in audioClients)
            {
                try
                {
                    using var voiceCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                    voiceCts.CancelAfter(TimeSpan.FromSeconds(35));
                    var response = await audioClient.GetResponseAsync(new[] { new ChatMessage(ChatRole.System, BaseSystemPrompt), msg }, null, voiceCts.Token);
                    await RecordUsageAsync("VoiceEvolution", response.Usage, true, ct);

                    var (transcription, evolutionText) = ParseVoiceJson(response.Text);
                    var cards = new List<CopilotActionCardDto>();

                    if (activePatientId.HasValue && activePatientId.Value != Guid.Empty)
                    {
                        cards.Add(new CopilotActionCardDto
                        {
                            ActionType = "CompleteWithEvolution",
                            Title = $"Salvar Evolução e Concluir Aula — {patientFirstName}",
                            Subtitle = "Salva o rascunho clínico no prontuário e marca a aula de hoje como Concluída (se houver).",
                            PayloadJson = JsonSerializer.Serialize(new
                            {
                                PatientId = activePatientId.Value,
                                Content = evolutionText,
                                MarkTodayAppointmentCompleted = true
                            })
                        });
                    }

                    return new CopilotChatResponseDto
                    {
                        ReplyText = evolutionText,
                        TranscribedAudioText = transcription,
                        ActionCards = cards,
                        UsedMonthlyQuota = used + 1,
                        MonthlyQuotaLimit = limit
                    };
                }
                catch (Exception ex)
                {
                    lastException = ex;
                    _logger.LogWarning(ex, "[SecretarIA Voice] Falha/sobrecarga ao transcrever áudio no modelo '{Model}'. Tentando próximo modelo.", modelName);
                }
            }

            _logger.LogError(lastException, "Erro ao processar áudio de evolução clínica em todos os modelos multimodais.");
            await RecordUsageAsync("VoiceEvolution", null, false, ct);
            return new CopilotChatResponseDto
            {
                ReplyText = "Não foi possível transcrever o áudio no momento. Tente gravar novamente ou digitar a evolução.",
                UsedMonthlyQuota = used,
                MonthlyQuotaLimit = limit
            };
        }

        public async Task<PatientBriefingDto> GetPatientBriefingAsync(Guid patientId, CancellationToken ct = default)
        {
            var patient = await _context.Patients.FirstOrDefaultAsync(p => p.Id == patientId, ct);
            if (patient == null)
                throw new KeyNotFoundException("Paciente não encontrado.");

            var firstName = AiGovernanceHelper.GetFirstNameOnly(patient.FullName);
            var (allowed, blocked, used, limit) = await CheckQuotaAsync(ct);
            if (!allowed)
            {
                return new PatientBriefingDto
                {
                    PatientId = patientId,
                    PatientFirstName = firstName,
                    SummaryMarkdown = blocked?.ReplyText ?? "Cota de IA indisponível.",
                    RemainingMonthlyQuota = Math.Max(0, limit - used)
                };
            }

            var evolutions = await _context.Evolutions
                .Where(e => e.PatientId == patientId)
                .OrderByDescending(e => e.Date)
                .Take(5)
                .Select(e => new { e.Date, e.Content })
                .ToListAsync(ct);

            var clinicalHistory = AiGovernanceHelper.RedactSensitivePii(patient.ClinicalHistory);
            var age = AiGovernanceHelper.CalculateAge(patient.BirthDate);

            if (evolutions.Count == 0 && string.IsNullOrWhiteSpace(clinicalHistory))
            {
                return new PatientBriefingDto
                {
                    PatientId = patientId,
                    PatientFirstName = firstName,
                    SummaryMarkdown = $"Ainda não há histórico clínico ou evoluções registradas para **{firstName}**.",
                    RemainingMonthlyQuota = Math.Max(0, limit - used)
                };
            }

            var chatClient = CreateChatClient(withFunctionInvocation: false);
            if (chatClient == null)
            {
                return new PatientBriefingDto
                {
                    PatientId = patientId,
                    PatientFirstName = firstName,
                    SummaryMarkdown = "⚙️ Configure `AiCopilot:ApiKey` para gerar o Briefing Inteligente pré-aula.",
                    RemainingMonthlyQuota = Math.Max(0, limit - used)
                };
            }

            var contextLines = new List<string>
            {
                $"Paciente: {firstName}" + (age.HasValue ? $", {age} anos" : ""),
                string.IsNullOrWhiteSpace(clinicalHistory) ? "" : $"Histórico Clínico: {clinicalHistory}"
            };

            foreach (var ev in evolutions)
            {
                contextLines.Add($"[{ev.Date:dd/MM/yyyy}] {AiGovernanceHelper.RedactSensitivePii(ev.Content)}");
            }

            var prompt =
                "Gere um Briefing Pré-Aula ultra objetivo em EXATAMENTE 3 tópicos curtos em Markdown:\n" +
                "1. **Queixa Principal / Restrições (Red Flags)**\n" +
                "2. **O que foi feito na última sessão**\n" +
                "3. **Foco sugerido para a sessão de hoje**\n\n" +
                string.Join("\n", contextLines.Where(x => !string.IsNullOrWhiteSpace(x)));

            try
            {
                using var briefingCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                briefingCts.CancelAfter(TimeSpan.FromSeconds(22));
                var response = await chatClient.GetResponseAsync(new[]
                {
                    new ChatMessage(ChatRole.System, BaseSystemPrompt),
                    new ChatMessage(ChatRole.User, prompt)
                }, new ChatOptions { MaxOutputTokens = 500 }, briefingCts.Token);

                await RecordUsageAsync("PatientBriefing", response.Usage, true, ct);

                return new PatientBriefingDto
                {
                    PatientId = patientId,
                    PatientFirstName = firstName,
                    SummaryMarkdown = response.Text ?? "Resumo pré-consulta indisponível.",
                    RemainingMonthlyQuota = Math.Max(0, limit - (used + 1))
                };
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Falha/timeout ao gerar resumo pré-consulta do paciente {PatientId}.", patientId);
                await RecordUsageAsync("PatientBriefing", null, false, ct);
                return new PatientBriefingDto
                {
                    PatientId = patientId,
                    PatientFirstName = firstName,
                    SummaryMarkdown = $"Não foi possível gerar o resumo pré-consulta de **{firstName}** agora (tempo limite excedido). Tente novamente em instantes.",
                    RemainingMonthlyQuota = Math.Max(0, limit - used)
                };
            }
        }

        // =========================================================================
        // AI-03: VISÃO COMPUTACIONAL (LAUDOS, FICHAS DE PAPEL E COMPROVANTES PIX)
        // =========================================================================

        public async Task<CopilotChatResponseDto> ProcessVisionAsync(
            byte[] imageBytes, string contentType, string visionMode, Guid? activePatientId, string? prompt, CancellationToken ct = default)
        {
            var (allowed, blocked, used, limit) = await CheckQuotaAsync(ct);
            if (!allowed && blocked != null) return blocked;

            var chatClient = CreateChatClient(withFunctionInvocation: false);
            if (chatClient == null)
            {
                return new CopilotChatResponseDto
                {
                    ReplyText = "⚙️ Chave de API de IA (`AiCopilot:ApiKey`) não configurada para análise de imagens.",
                    UsedMonthlyQuota = used,
                    MonthlyQuotaLimit = limit
                };
            }

            var mode = (visionMode ?? "exam").Trim().ToLowerInvariant();
            var featureType = mode switch
            {
                "pix_receipt" => "VisionPayment",
                "paper_form" => "VisionPaperForm",
                _ => "VisionDocument"
            };

            var instruction = mode switch
            {
                "pix_receipt" =>
                    "Analise este comprovante de pagamento PIX/transferência. Retorne APENAS um JSON válido: " +
                    "{ \"payerName\": \"nome do pagador\", \"amount\": 150.00, \"dateIso\": \"yyyy-MM-dd\", \"summary\": \"resumo curto\" }.",
                "paper_form" =>
                    "Digitalize esta ficha de paciente em papel. Retorne APENAS um JSON válido: " +
                    "{ \"fullName\": \"nome completo\", \"phone\": \"somente digitos\", \"email\": \"\", \"clinicalHistory\": \"resumo clinico\", \"summary\": \"resumo da leitura\" }.",
                _ =>
                    "Analise esta foto de exame/laudo médico (ressonância, raio-x, encaminhamento). " +
                    "Extraia os achados clínicos relevantes em Markdown objetivo (lembrando que é um rascunho auxiliar para o fisioterapeuta, sem emitir diagnóstico definitivo)."
            };

            if (!string.IsNullOrWhiteSpace(prompt))
                instruction += $"\nPedido adicional do profissional: {AiGovernanceHelper.RedactSensitivePii(prompt)}";

            var msg = new ChatMessage(ChatRole.User, new List<AIContent>
            {
                new TextContent(instruction),
                new DataContent(imageBytes, string.IsNullOrWhiteSpace(contentType) ? "image/jpeg" : contentType)
            });

            try
            {
                using var voiceCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
                voiceCts.CancelAfter(TimeSpan.FromSeconds(35));
                var response = await chatClient.GetResponseAsync(new[] { new ChatMessage(ChatRole.System, BaseSystemPrompt), msg }, null, voiceCts.Token);
                await RecordUsageAsync(featureType, response.Usage, true, ct);

                var rawText = response.Text ?? "";
                var cards = new List<CopilotActionCardDto>();
                string replyText = rawText;

                if (mode == "pix_receipt")
                {
                    replyText = await BuildPixActionCardAsync(rawText, cards, ct);
                }
                else if (mode == "paper_form")
                {
                    replyText = BuildPaperFormActionCard(rawText, cards);
                }
                else if (activePatientId.HasValue && activePatientId.Value != Guid.Empty)
                {
                    cards.Add(new CopilotActionCardDto
                    {
                        ActionType = "SaveExamSummary",
                        Title = "Anexar Resumo do Exame ao Prontuário",
                        Subtitle = "Salva o resumo estruturado como registro de evolução do paciente selecionado.",
                        PayloadJson = JsonSerializer.Serialize(new
                        {
                            PatientId = activePatientId.Value,
                            Content = $"**Resumo de Laudo/Exame (via SecretarIA)**\n\n{rawText}"
                        })
                    });
                }

                return new CopilotChatResponseDto
                {
                    ReplyText = replyText,
                    ActionCards = cards,
                    UsedMonthlyQuota = used + 1,
                    MonthlyQuotaLimit = limit
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao processar visão computacional ({Mode}).", mode);
                await RecordUsageAsync(featureType, null, false, ct);
                return new CopilotChatResponseDto
                {
                    ReplyText = "Não foi possível analisar a imagem no momento. Verifique se a foto está nítida e tente novamente.",
                    UsedMonthlyQuota = used,
                    MonthlyQuotaLimit = limit
                };
            }
        }

        private async Task<string> BuildPixActionCardAsync(string rawText, List<CopilotActionCardDto> cards, CancellationToken ct)
        {
            var json = ExtractJsonBlock(rawText);
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                var amount = root.TryGetProperty("amount", out var amtEl) && amtEl.ValueKind == JsonValueKind.Number ? amtEl.GetDecimal() : 0m;
                var payer = root.TryGetProperty("payerName", out var pEl) ? pEl.GetString() ?? "" : "";
                var dateStr = root.TryGetProperty("dateIso", out var dEl) ? dEl.GetString() ?? "" : "";

                var pending = await _paymentService.GetPendingPaymentsAsync(DateTime.Today);
                var matched = pending.FirstOrDefault(p =>
                    (amount > 0 && Math.Abs(p.Amount - amount) <= 1.00m) ||
                    (!string.IsNullOrWhiteSpace(payer) && p.PatientName.Contains(payer.Split(' ').First(), StringComparison.OrdinalIgnoreCase)));

                if (matched != null)
                {
                    cards.Add(new CopilotActionCardDto
                    {
                        ActionType = "ConfirmPayment",
                        Title = $"Confirmar Baixa de R$ {(amount > 0 ? amount : matched.Amount):N2} — {AiGovernanceHelper.GetFirstNameOnly(matched.PatientName)}",
                        Subtitle = $"Vencimento {matched.DueDate:dd/MM/yyyy} • Pagador no comprovante: {payer}",
                        PayloadJson = JsonSerializer.Serialize(new
                        {
                            PaymentId = matched.Id,
                            PaymentMethod = "Pix",
                            Amount = amount > 0 ? amount : matched.Amount
                        })
                    });

                    return $"✅ Comprovante PIX identificado (**R$ {(amount > 0 ? amount : matched.Amount):N2}** em {dateStr}). Encontrei uma parcela pendente compatível — clique abaixo para confirmar a baixa.";
                }

                return $"📄 Comprovante PIX lido: **R$ {amount:N2}** (Pagador: {payer}, Data: {dateStr}). Não encontrei uma parcela pendente com valor exato neste mês.";
            }
            catch
            {
                return rawText;
            }
        }

        private static string BuildPaperFormActionCard(string rawText, List<CopilotActionCardDto> cards)
        {
            var json = ExtractJsonBlock(rawText);
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                var fullName = root.TryGetProperty("fullName", out var nEl) ? nEl.GetString() ?? "" : "";
                var phone = root.TryGetProperty("phone", out var phEl) ? phEl.GetString() ?? "" : "";
                var email = root.TryGetProperty("email", out var emEl) ? emEl.GetString() : null;
                var history = root.TryGetProperty("clinicalHistory", out var hEl) ? hEl.GetString() : null;

                if (!string.IsNullOrWhiteSpace(fullName))
                {
                    var dto = new CreatePatientDto
                    {
                        FullName = fullName,
                        Phone = new string(phone.Where(char.IsDigit).ToArray()),
                        Email = email,
                        ClinicalHistory = history
                    };

                    cards.Add(new CopilotActionCardDto
                    {
                        ActionType = "CreatePatientFromPaper",
                        Title = $"Cadastrar Paciente: {fullName}",
                        Subtitle = string.IsNullOrWhiteSpace(dto.Phone) ? "Sem telefone identificado" : $"Telefone: {dto.Phone}",
                        PayloadJson = JsonSerializer.Serialize(dto)
                    });

                    return $"📝 Ficha digitalizada com sucesso para **{fullName}**. Revise e clique abaixo para cadastrar o paciente.";
                }
            }
            catch { }

            return rawText;
        }

        // =========================================================================
        // HUMAN-IN-THE-LOOP: EXECUÇÃO PÓS-CONFIRMAÇÃO EM 1 CLIQUE
        // =========================================================================

        public async Task<ExecuteCopilotActionResponseDto> ExecuteActionAsync(ExecuteCopilotActionRequestDto request, CancellationToken ct = default)
        {
            var opts = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };

            try
            {
                switch (request.ActionType)
                {
                    case "CreateAppointment":
                    {
                        var dto = JsonSerializer.Deserialize<CreateAppointmentDto>(request.PayloadJson, opts)
                                  ?? throw new InvalidOperationException("Payload de agendamento inválido.");
                        dto.ProfessionalId ??= _currentUser.UserId;
                        var created = await _appointmentService.CreateAsync(dto, ct);
                        return new ExecuteCopilotActionResponseDto
                        {
                            Success = true,
                            Message = $"Agendamento criado para {created.Start:dd/MM/yyyy HH:mm}!",
                            NavigateUrl = $"/agenda?view=desk&date={created.Start:yyyy-MM-dd}"
                        };
                    }

                    case "RescheduleAppointment":
                    {
                        using var doc = JsonDocument.Parse(request.PayloadJson);
                        var apptId = doc.RootElement.GetProperty("AppointmentId").GetGuid();
                        var newStart = doc.RootElement.GetProperty("NewStart").GetDateTime();
                        var newEnd = doc.RootElement.GetProperty("NewEnd").GetDateTime();
                        var reason = doc.RootElement.TryGetProperty("Reason", out var rEl) ? rEl.GetString() : "Remarcado via SecretarIA";

                        var existing = await _appointmentService.GetByIdAsync(apptId, ct)
                                       ?? throw new KeyNotFoundException("Agendamento não encontrado.");

                        await _appointmentService.UpdateAsync(new UpdateAppointmentDto
                        {
                            Id = existing.Id,
                            PatientId = existing.PatientId,
                            ProfessionalId = existing.ProfessionalId,
                            Start = newStart,
                            End = newEnd,
                            Status = existing.Status,
                            Notes = existing.Notes,
                            ServiceTypeId = existing.ServiceTypeId,
                            ServicePrice = existing.ServicePrice,
                            IsHomeCare = existing.IsHomeCare,
                            HomeCareAddress = existing.HomeCareAddress,
                            HomeCareDistanceKm = existing.HomeCareDistanceKm,
                            HomeCareTravelCost = existing.HomeCareTravelCost,
                            RescheduleReason = reason
                        }, ct);

                        return new ExecuteCopilotActionResponseDto
                        {
                            Success = true,
                            Message = $"Agendamento remarcado para {newStart:dd/MM/yyyy HH:mm}!",
                            NavigateUrl = $"/agenda?view=desk&date={newStart:yyyy-MM-dd}"
                        };
                    }

                    case "CompleteWithEvolution":
                    case "SaveExamSummary":
                    {
                        using var doc = JsonDocument.Parse(request.PayloadJson);
                        var patientId = doc.RootElement.GetProperty("PatientId").GetGuid();
                        var content = doc.RootElement.GetProperty("Content").GetString() ?? "";
                        var markToday = doc.RootElement.TryGetProperty("MarkTodayAppointmentCompleted", out var mEl) && mEl.GetBoolean();

                        await _evolutionService.CreateAsync(new CreateEvolutionDto
                        {
                            PatientId = patientId,
                            Date = DateTime.Now,
                            Content = content
                        }, ct);

                        if (markToday)
                        {
                            var today = DateTime.Today;
                            var todayAppt = await _context.Appointments
                                .FirstOrDefaultAsync(a => a.PatientId == patientId
                                    && a.Start >= today && a.Start < today.AddDays(1)
                                    && a.Status != AppointmentStatus.Canceled
                                    && a.Status != AppointmentStatus.Completed, ct);

                            if (todayAppt != null)
                            {
                                await _appointmentService.UpdateAsync(new UpdateAppointmentDto
                                {
                                    Id = todayAppt.Id,
                                    PatientId = todayAppt.PatientId,
                                    ProfessionalId = todayAppt.ProfessionalId,
                                    Start = todayAppt.Start,
                                    End = todayAppt.End,
                                    Status = AppointmentStatus.Completed,
                                    Notes = todayAppt.Notes,
                                    ServiceTypeId = todayAppt.ServiceTypeId,
                                    ServicePrice = todayAppt.ServicePrice,
                                    IsHomeCare = todayAppt.IsHomeCare,
                                    HomeCareAddress = todayAppt.HomeCareAddress,
                                    HomeCareDistanceKm = todayAppt.HomeCareDistanceKm,
                                    HomeCareTravelCost = todayAppt.HomeCareTravelCost
                                }, ct);
                            }
                        }

                        return new ExecuteCopilotActionResponseDto
                        {
                            Success = true,
                            Message = markToday ? "Evolução salva e aula de hoje concluída!" : "Registro salvo no prontuário do paciente!",
                            NavigateUrl = $"/patients/{patientId}/360"
                        };
                    }

                    case "ConfirmPayment":
                    {
                        using var doc = JsonDocument.Parse(request.PayloadJson);
                        var paymentId = doc.RootElement.GetProperty("PaymentId").GetGuid();
                        var method = doc.RootElement.TryGetProperty("PaymentMethod", out var pm) ? pm.GetString() : "Pix";
                        decimal? amt = doc.RootElement.TryGetProperty("Amount", out var aEl) && aEl.ValueKind == JsonValueKind.Number ? aEl.GetDecimal() : null;

                        await _paymentService.MarkAsPaidAsync(paymentId, method, amt);
                        return new ExecuteCopilotActionResponseDto
                        {
                            Success = true,
                            Message = "Pagamento baixado com sucesso!",
                            NavigateUrl = "/finance"
                        };
                    }

                    case "CreatePatientFromPaper":
                    {
                        var dto = JsonSerializer.Deserialize<CreatePatientDto>(request.PayloadJson, opts)
                                  ?? throw new InvalidOperationException("Dados do paciente inválidos.");
                        var id = await _patientService.CreatePatientAsync(dto, ct);
                        return new ExecuteCopilotActionResponseDto
                        {
                            Success = true,
                            Message = $"Paciente {dto.FullName} cadastrado com sucesso!",
                            NavigateUrl = $"/patients/{id}"
                        };
                    }

                    default:
                        return new ExecuteCopilotActionResponseDto
                        {
                            Success = false,
                            Message = $"Tipo de ação '{request.ActionType}' não suportado."
                        };
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Erro ao executar ação confirmada do Copilot: {ActionType}", request.ActionType);
                return new ExecuteCopilotActionResponseDto
                {
                    Success = false,
                    Message = $"Não foi possível concluir a ação: {ex.Message}"
                };
            }
        }

        // =========================================================================
        // AI-04: GOVERNANÇA, AUDITORIA DE CUSTOS & CONTROLE DE LIMITES DE IA
        // =========================================================================

        public async Task<AiGovernanceOverviewDto> GetGovernanceOverviewAsync(bool includeAllTenants, CancellationToken ct = default)
        {
            var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var currentTenantId = _currentUser.TenantId;

            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == currentTenantId, ct);
            var currentLogs = await _context.AiUsageLogs
                .Where(l => l.CreatedAt >= monthStart)
                .OrderByDescending(l => l.CreatedAt)
                .ToListAsync(ct);

            var userIds = currentLogs.Select(l => l.UserId).Distinct().ToList();
            var userNames = await _context.Users
                .Where(u => userIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName, ct);

            var overview = new AiGovernanceOverviewDto
            {
                CurrentTenant = BuildQuotaStatus(tenant, currentLogs),
                RecentLogs = currentLogs.Take(30).Select(l => new AiUsageLogDto
                {
                    Id = l.Id,
                    UserName = userNames.TryGetValue(l.UserId, out var n) ? n : "Usuário",
                    FeatureType = l.FeatureType,
                    ModelName = l.ModelName,
                    InputTokens = l.InputTokens,
                    OutputTokens = l.OutputTokens,
                    EstimatedCostUsd = l.EstimatedCostUsd,
                    Success = l.Success,
                    CreatedAt = l.CreatedAt
                }).ToList()
            };

            if (includeAllTenants)
            {
                var allTenants = await _context.Tenants.OrderBy(t => t.Name).ToListAsync(ct);
                var allMonthLogs = await _context.AiUsageLogs
                    .IgnoreQueryFilters()
                    .Where(l => l.CreatedAt >= monthStart)
                    .ToListAsync(ct);

                var grouped = allMonthLogs.GroupBy(l => l.TenantId).ToDictionary(g => g.Key, g => g.ToList());
                overview.AllTenants = allTenants
                    .Select(t => BuildQuotaStatus(t, grouped.TryGetValue(t.Id, out var tLogs) ? tLogs : new List<AiUsageLog>()))
                    .OrderByDescending(x => x.UsedThisMonth)
                    .ToList();
            }

            return overview;
        }

        public async Task<AiQuotaStatusDto?> UpdateTenantAiLimitAsync(Guid targetTenantId, UpdateTenantAiLimitDto dto, CancellationToken ct = default)
        {
            var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == targetTenantId, ct);
            if (tenant == null) return null;

            tenant.MonthlyAiCreditsLimit = dto.MonthlyAiCreditsLimit.HasValue && dto.MonthlyAiCreditsLimit.Value >= 0
                ? dto.MonthlyAiCreditsLimit.Value
                : null;
            tenant.IsAiEnabled = dto.IsAiEnabled;

            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("UpdateAiLimit", "Tenant", tenant.Id.ToString(),
                $"Limite de IA atualizado: Enabled={tenant.IsAiEnabled}, Limit={tenant.MonthlyAiCreditsLimit?.ToString() ?? "Padrão do Plano"}.",
                null, dto);

            var monthStart = new DateTime(DateTime.UtcNow.Year, DateTime.UtcNow.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var logs = await _context.AiUsageLogs.IgnoreQueryFilters()
                .Where(l => l.TenantId == targetTenantId && l.CreatedAt >= monthStart)
                .ToListAsync(ct);

            return BuildQuotaStatus(tenant, logs);
        }

        private static AiQuotaStatusDto BuildQuotaStatus(Tenant? tenant, List<AiUsageLog> monthLogs)
        {
            var successLogs = monthLogs.Where(l => l.Success).ToList();
            return new AiQuotaStatusDto
            {
                TenantId = tenant?.Id ?? Guid.Empty,
                TenantName = tenant?.Name ?? "Clínica",
                SubscriptionPlan = tenant?.SubscriptionPlan ?? "Trial",
                IsAiEnabled = tenant?.IsAiEnabled ?? true,
                MonthlyLimit = AiGovernanceHelper.ResolveEffectiveMonthlyLimit(tenant?.SubscriptionPlan, tenant?.MonthlyAiCreditsLimit),
                HasCustomOverride = tenant?.MonthlyAiCreditsLimit.HasValue == true,
                UsedThisMonth = successLogs.Count,
                TotalInputTokens = successLogs.Sum(l => (long)l.InputTokens),
                TotalOutputTokens = successLogs.Sum(l => (long)l.OutputTokens),
                EstimatedCostUsd = Math.Round(successLogs.Sum(l => l.EstimatedCostUsd), 6),
                UsageByFeature = successLogs.GroupBy(l => l.FeatureType).ToDictionary(g => g.Key, g => g.Count())
            };
        }

        private static (string Transcription, string Evolution) ParseVoiceJson(string? rawText)
        {
            if (string.IsNullOrWhiteSpace(rawText)) return ("", "");
            var json = ExtractJsonBlock(rawText);
            try
            {
                using var doc = JsonDocument.Parse(json);
                var tr = doc.RootElement.TryGetProperty("transcription", out var tEl) ? tEl.GetString() ?? "" : "";
                var ev = doc.RootElement.TryGetProperty("clinicalEvolution", out var eEl) ? eEl.GetString() ?? rawText : rawText;
                return (tr, ev);
            }
            catch
            {
                return ("", rawText);
            }
        }

        private static string ExtractJsonBlock(string text)
        {
            var start = text.IndexOf('{');
            var end = text.LastIndexOf('}');
            return start >= 0 && end > start ? text.Substring(start, end - start + 1) : text;
        }
    }
}
