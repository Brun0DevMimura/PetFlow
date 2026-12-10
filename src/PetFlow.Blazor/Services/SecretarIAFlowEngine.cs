using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PetFlow.Shared.DTOs.Appointments;
using PetFlow.Shared.DTOs.Copilot;
using PetFlow.Shared.DTOs.Evolutions;
using PetFlow.Shared.DTOs.Patients;
using PetFlow.Shared.DTOs.Products;

namespace PetFlow.Blazor.Services
{
    public class FlowResponse
    {
        public bool Handled { get; set; }
        public string ReplyText { get; set; } = string.Empty;
        public bool IsAutomation { get; set; } = true;
        public List<string> QuickOptions { get; set; } = new();
        public string? WhatsAppUrl { get; set; }
        public string? DownloadFileName { get; set; }
        public string? DownloadContent { get; set; }
        public string? NavigateRoute { get; set; }
        public string? NavigateLabel { get; set; }
    }

    /// <summary>
    /// Motor de Automações Conversacionais da SecretarIA (0 créditos de IA).
    /// Gerencia fluxos guiados de Paciente (CRU + CSV), Agenda, Evoluções (com resumo IA + wa.me), Estoque e Financeiro.
    /// </summary>
    public class SecretarIAFlowEngine
    {
        private readonly IPatientService _patientService;
        private readonly IAppointmentService _appointmentService;
        private readonly IEvolutionService _evolutionService;
        private readonly IProductService _productService;
        private readonly ICopilotClientService _copilotService;

        private string? _activeFlow;
        private string? _step;

        // Estado: Cadastrar / Editar Paciente
        private readonly CreatePatientDto _draftPatient = new();
        private bool _isCompleteRegistration;
        private string? _correctionField;
        private PatientDto? _selectedPatient;

        // Estado: Agendar
        private DateTime _draftStart;

        // Estado: Evoluções
        private List<EvolutionDto> _loadedEvolutions = new();

        // Estado: Estoque / Produto
        private readonly CreateProductDto _draftProduct = new();

        public bool HasActiveFlow => !string.IsNullOrEmpty(_activeFlow);

        public SecretarIAFlowEngine(
            IPatientService patientService,
            IAppointmentService appointmentService,
            IEvolutionService evolutionService,
            IProductService productService,
            ICopilotClientService copilotService)
        {
            _patientService = patientService;
            _appointmentService = appointmentService;
            _evolutionService = evolutionService;
            _productService = productService;
            _copilotService = copilotService;
        }

        public void Reset()
        {
            _activeFlow = null;
            _step = null;
            _correctionField = null;
            _selectedPatient = null;
            _loadedEvolutions.Clear();
        }

        public async Task<FlowResponse> TryHandleAsync(string rawInput)
        {
            var input = (rawInput ?? string.Empty).Trim();
            if (string.IsNullOrWhiteSpace(input))
                return new FlowResponse { Handled = false };

            var norm = Normalize(input);

            if (HasActiveFlow && (norm is "cancelar" or "sair" or "parar" or "voltar ao inicio"))
            {
                Reset();
                return Ok("Fluxo cancelado. Como posso ajudar agora?");
            }

            if (HasActiveFlow)
            {
                return _activeFlow switch
                {
                    "create_patient" => await HandleCreatePatientAsync(input, norm),
                    "edit_patient" => await HandleEditPatientAsync(input, norm),
                    "create_appointment" => await HandleCreateAppointmentAsync(input, norm),
                    "evolutions" => await HandleEvolutionsAsync(input, norm),
                    "create_product" => await HandleCreateProductAsync(input, norm),
                    _ => new FlowResponse { Handled = false }
                };
            }

            // 1. Cadastro em massa (CSV)
            if (MatchesAny(norm, "cadastrar em massa", "importar pacientes", "subir planilha", "baixar csv", "modelo csv", "planilha de pacientes", "importar lista"))
            {
                return BuildCsvMassImportResponse();
            }

            // 2. Cadastrar Paciente
            if (MatchesAny(norm, "cadastrar paciente", "novo paciente", "adicionar paciente", "criar ficha", "registrar aluno", "incluir paciente", "quero cadastrar", "cadastro de paciente"))
            {
                Reset();
                _activeFlow = "create_patient";
                _step = "choose_mode_type";
                return new FlowResponse
                {
                    Handled = true,
                    ReplyText = "Vamos cadastrar! Você deseja fazer um **cadastro individual** aqui pelo chat ou **cadastrar em massa via CSV**?",
                    QuickOptions = new() { "Cadastro individual", "Cadastrar em massa (CSV)", "Cancelar" }
                };
            }

            // 3. Editar Paciente
            if (MatchesAny(norm, "editar paciente", "alterar paciente", "atualizar cadastro", "mudar telefone", "corrigir dados do", "trocar plano do"))
            {
                Reset();
                _activeFlow = "edit_patient";
                _step = "ask_name";
                return Ok("Qual o **nome do paciente** que você deseja editar?");
            }

            // 4. Consulta 360º do Paciente (Ficha, Anamnese, Plano/Sessões, Contrato)
            if (MatchesAny(norm, "buscar paciente", "ficha do ", "ficha da ", "dados do ", "dados da ", "ver paciente", "consultar paciente", "anamnese do ", "anamnese da ", "contrato do ", "contrato da ", "quantas sessoes", "plano do ", "plano da "))
            {
                var term = ExtractTargetName(input, new[] { "buscar paciente", "ficha do", "ficha da", "dados do", "dados da", "ver paciente", "consultar paciente", "anamnese do", "anamnese da", "contrato do", "contrato da", "quantas sessoes", "plano do", "plano da" });
                if (!string.IsNullOrWhiteSpace(term))
                    return await BuildPatient360ResponseAsync(term);
            }

            // 4b. Pacientes com agendamento ativo (0 créditos)
            if (MatchesAny(norm, "com agendamento", "pacientes com agendamento", "quem tem agendamento"))
            {
                var all = await _patientService.GetAllAsync();
                var withAppt = all.Where(p => p.NextAppointment.HasValue).OrderBy(p => p.NextAppointment).Take(15).ToList();
                if (withAppt.Count == 0)
                    return Ok("Nenhum paciente possui agendamento futuro no momento.");

                var sb = new StringBuilder($"**Pacientes com agendamento ativo ({withAppt.Count}):**\n\n");
                foreach (var p in withAppt)
                    sb.AppendLine($"- **{p.FullName}** — próximo: {p.NextAppointment!.Value:dd/MM/yyyy HH:mm}");
                return new FlowResponse
                {
                    Handled = true,
                    ReplyText = sb.ToString(),
                    NavigateRoute = "/patients",
                    NavigateLabel = "Ver Pacientes"
                };
            }

            // 4c. Reagendamento / Mudar status (0 créditos — guia rápido)
            if (MatchesAny(norm, "reagendamento", "reagendar aula", "mudar status do paciente", "mudar status"))
            {
                var todayAppts = await _appointmentService.GetByDateRangeAsync(DateTime.Today, DateTime.Today.AddDays(7));
                if (todayAppts.Count == 0)
                    return new FlowResponse
                    {
                        Handled = true,
                        ReplyText = "Não encontrei agendamentos nos próximos 7 dias para alterar.",
                        NavigateRoute = "/agenda",
                        NavigateLabel = "Abrir Agenda"
                    };

                var sb = new StringBuilder("**Próximos agendamentos (7 dias):**\n\n");
                foreach (var a in todayAppts.OrderBy(x => x.Start).Take(8))
                    sb.AppendLine($"- **{a.PatientName}** — {a.Start:dd/MM HH:mm} (*{a.Status}*)");
                sb.AppendLine("\nPara reagendar ou alterar o status com precisão, diga por exemplo: *\"Remarcar Carla para amanhã às 10h\"* ou abra direto na Agenda.");
                return new FlowResponse
                {
                    Handled = true,
                    ReplyText = sb.ToString(),
                    NavigateRoute = "/agenda",
                    NavigateLabel = "Abrir Agenda"
                };
            }

            // 5. Agendar Aula
            if (MatchesAny(norm, "agendar", "marcar aula", "marcar sessao", "novo agendamento", "encaixar paciente", "colocar na agenda", "reservar horario"))
            {
                // Se a mensagem já tem data/hora complexa em linguagem natural, deixa a IA com Function Calling tratar
                if (norm.Length > 32 && (norm.Contains("amanha") || norm.Contains("hoje") || norm.Contains("h") || norm.Contains(":")))
                    return new FlowResponse { Handled = false };

                Reset();
                _activeFlow = "create_appointment";
                _step = "ask_patient";
                return Ok("Vamos agendar uma aula (0 créditos). Qual o **nome do paciente**?");
            }

            // 6. Evoluções & Relatórios
            if (MatchesAny(norm, "evolucoes do", "evolucoes da", "evolucao do", "evolucao da", "registrar evolucao", "anotar evolucao", "ditar evolucao", "historico clinico", "relatorio do", "relatorio da", "relatorio familia", "resumo das evolucoes"))
            {
                Reset();
                _activeFlow = "evolutions";
                var term = ExtractTargetName(input, new[] { "evolucoes do", "evolucoes da", "evolucao do", "evolucao da", "registrar evolucao", "anotar evolucao", "ditar evolucao", "historico clinico", "relatorio do", "relatorio da", "relatorio familia", "resumo das evolucoes" });
                if (!string.IsNullOrWhiteSpace(term))
                {
                    return await ResolvePatientForEvolutionsAsync(term);
                }
                _step = "ask_patient";
                return Ok("De qual **paciente** você deseja consultar, registrar ou gerar relatório de evoluções?");
            }

            // 7. Estoque / Produtos (CRU)
            if (MatchesAny(norm, "cadastrar produto", "novo produto", "adicionar produto"))
            {
                Reset();
                _activeFlow = "create_product";
                _step = "ask_name";
                return Ok("Vamos cadastrar um produto no estoque (0 créditos). Qual o **nome do produto**?");
            }

            if (MatchesAny(norm, "estoque", "produtos", "estoque baixo"))
            {
                return await BuildStockSummaryResponseAsync();
            }

            return new FlowResponse { Handled = false };
        }

        // =========================================================================
        // FLUXO 1: CADASTRAR PACIENTE (INDIVIDUAL + MASSA CSV)
        // =========================================================================
        private async Task<FlowResponse> HandleCreatePatientAsync(string input, string norm)
        {
            switch (_step)
            {
                case "choose_mode_type":
                    if (norm.Contains("massa") || norm.Contains("csv"))
                    {
                        Reset();
                        return BuildCsvMassImportResponse();
                    }
                    _step = "ask_name";
                    return Ok("Perfeito! Qual o **nome completo** do paciente? *(Você pode digitar ou falar no microfone)*");

                case "ask_name":
                    var all = await _patientService.GetAllAsync();
                    var match = all.FirstOrDefault(p => Normalize(p.FullName).Contains(norm) || norm.Contains(Normalize(p.FullName)));
                    _draftPatient.FullName = input;
                    if (match != null)
                    {
                        _selectedPatient = match;
                        _step = "confirm_duplicate";
                        return new FlowResponse
                        {
                            Handled = true,
                            ReplyText = $"Já encontrei **{match.FullName}** ({match.Phone}) cadastrado(a). Deseja **editar o cadastro existente** ou **continuar criando um novo**?",
                            QuickOptions = new() { "Editar existente", "Continuar novo cadastro", "Cancelar" }
                        };
                    }
                    _step = "ask_simple_or_complete";
                    return new FlowResponse
                    {
                        Handled = true,
                        ReplyText = $"Nome anotado: **{input}**. Prefere **Cadastro Simples** (apenas obrigatórios) ou **Cadastro Completo**?",
                        QuickOptions = new() { "Simples", "Completo", "Cancelar" }
                    };

                case "confirm_duplicate":
                    if (norm.Contains("editar") && _selectedPatient != null)
                    {
                        _activeFlow = "edit_patient";
                        _step = "ask_field";
                        return new FlowResponse
                        {
                            Handled = true,
                            ReplyText = $"Certo! Qual campo de **{_selectedPatient.FullName}** você quer alterar?",
                            QuickOptions = new() { "Telefone", "E-mail", "CPF", "Endereço", "Cancelar" }
                        };
                    }
                    _step = "ask_simple_or_complete";
                    return new FlowResponse
                    {
                        Handled = true,
                        ReplyText = "Beleza, vamos seguir com um novo cadastro. Prefere **Cadastro Simples** ou **Cadastro Completo**?",
                        QuickOptions = new() { "Simples", "Completo", "Cancelar" }
                    };

                case "ask_simple_or_complete":
                    _isCompleteRegistration = norm.Contains("completo");
                    _step = "ask_phone";
                    return new FlowResponse
                    {
                        Handled = true,
                        ReplyText = "Qual o **WhatsApp / Telefone** do paciente? *(Ou clique em Pular)*",
                        QuickOptions = new() { "Pular" }
                    };

                case "ask_phone":
                    _draftPatient.Phone = norm == "pular" ? string.Empty : input;
                    if (!_isCompleteRegistration)
                    {
                        _step = "review";
                        return BuildPatientReviewResponse();
                    }
                    _step = "ask_cpf";
                    return new FlowResponse { Handled = true, ReplyText = "Informe o **CPF** (ou diga *pular*):", QuickOptions = new() { "Pular" } };

                case "ask_cpf":
                    _draftPatient.CPF = norm == "pular" ? null : input;
                    _step = "ask_email";
                    return new FlowResponse { Handled = true, ReplyText = "Informe o **E-mail** (ou diga *pular*):", QuickOptions = new() { "Pular" } };

                case "ask_email":
                    _draftPatient.Email = norm == "pular" ? null : input;
                    _step = "ask_birthdate";
                    return new FlowResponse { Handled = true, ReplyText = "Informe a **Data de Nascimento** (ex: `15/08/1990` ou *pular*):", QuickOptions = new() { "Pular" } };

                case "ask_birthdate":
                    if (norm != "pular" && DateTime.TryParseExact(input, new[] { "dd/MM/yyyy", "d/M/yyyy", "yyyy-MM-dd" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var dob))
                        _draftPatient.BirthDate = dob;
                    _step = "ask_address";
                    return new FlowResponse { Handled = true, ReplyText = "Informe o **Endereço** (ou diga *pular*):", QuickOptions = new() { "Pular" } };

                case "ask_address":
                    _draftPatient.Address = norm == "pular" ? null : input;
                    _step = "review";
                    return BuildPatientReviewResponse();

                case "review":
                    if (norm.Contains("confirmar") || norm.Contains("salvar") || norm == "sim")
                    {
                        await _patientService.CreateAsync(_draftPatient);
                        var createdName = _draftPatient.FullName;
                        Reset();
                        return new FlowResponse
                        {
                            Handled = true,
                            ReplyText = $"Paciente **{createdName}** cadastrado(a) com sucesso (0 créditos de IA)!",
                            NavigateRoute = "/patients",
                            NavigateLabel = "Abrir Pacientes"
                        };
                    }
                    if (norm.Contains("corrigir") || norm.Contains("editar") || norm.Contains("alterar"))
                    {
                        _step = "ask_correction_field";
                        return new FlowResponse
                        {
                            Handled = true,
                            ReplyText = "Qual campo você deseja corrigir?",
                            QuickOptions = new() { "Nome", "Telefone", "CPF", "E-mail", "Nascimento", "Endereço" }
                        };
                    }
                    return BuildPatientReviewResponse();

                case "ask_correction_field":
                    _correctionField = norm;
                    _step = "apply_correction";
                    return Ok($"Informe o novo valor para **{input}**:");

                case "apply_correction":
                    if (_correctionField != null)
                    {
                        if (_correctionField.Contains("nome")) _draftPatient.FullName = input;
                        else if (_correctionField.Contains("tel") || _correctionField.Contains("whats")) _draftPatient.Phone = input;
                        else if (_correctionField.Contains("cpf")) _draftPatient.CPF = input;
                        else if (_correctionField.Contains("mail")) _draftPatient.Email = input;
                        else if (_correctionField.Contains("nasc") && DateTime.TryParseExact(input, new[] { "dd/MM/yyyy", "d/M/yyyy" }, CultureInfo.InvariantCulture, DateTimeStyles.None, out var d)) _draftPatient.BirthDate = d;
                        else if (_correctionField.Contains("end")) _draftPatient.Address = input;
                    }
                    _step = "review";
                    return BuildPatientReviewResponse();
            }

            return new FlowResponse { Handled = false };
        }

        private FlowResponse BuildPatientReviewResponse()
        {
            var sb = new StringBuilder();
            sb.AppendLine("**Confira os dados do cadastro antes de salvar:**\n");
            sb.AppendLine($"- **Nome:** {_draftPatient.FullName}");
            sb.AppendLine($"- **Telefone:** {(string.IsNullOrWhiteSpace(_draftPatient.Phone) ? "Não informado" : _draftPatient.Phone)}");
            if (!string.IsNullOrWhiteSpace(_draftPatient.CPF)) sb.AppendLine($"- **CPF:** {_draftPatient.CPF}");
            if (!string.IsNullOrWhiteSpace(_draftPatient.Email)) sb.AppendLine($"- **E-mail:** {_draftPatient.Email}");
            if (_draftPatient.BirthDate.HasValue) sb.AppendLine($"- **Nascimento:** {_draftPatient.BirthDate.Value:dd/MM/yyyy}");
            if (!string.IsNullOrWhiteSpace(_draftPatient.Address)) sb.AppendLine($"- **Endereço:** {_draftPatient.Address}");
            sb.AppendLine("\nOs dados estão corretos?");

            return new FlowResponse
            {
                Handled = true,
                ReplyText = sb.ToString(),
                QuickOptions = new() { "Confirmar e Salvar", "Corrigir um campo", "Cancelar" }
            };
        }

        private static FlowResponse BuildCsvMassImportResponse()
        {
            var csv = "NomeCompleto,Telefone,Email,CPF,DataNascimento,Endereco\n" +
                      "Maria Silva,(11) 99999-0001,maria@email.com,123.456.789-00,15/05/1988,Rua Exemplo 100\n" +
                      "João Santos,(11) 99999-0002,joao@email.com,,20/10/1992,\n";

            return new FlowResponse
            {
                Handled = true,
                ReplyText = "**Cadastro em Massa via CSV (0 créditos)**\n\n" +
                            "1. Baixe a planilha modelo clicando no botão abaixo.\n" +
                            "2. Preencha os pacientes mantendo os cabeçalhos da primeira linha.\n" +
                            "3. Acesse a página **Pacientes** e clique em **Importar CSV** para subir todos de uma vez.",
                DownloadFileName = "modelo_pacientes_petflow.csv",
                DownloadContent = csv,
                NavigateRoute = "/patients",
                NavigateLabel = "Ir para Pacientes (Importar CSV)"
            };
        }

        // =========================================================================
        // FLUXO 2: CONSULTA 360º E EDIÇÃO DO PACIENTE
        // =========================================================================
        private async Task<FlowResponse> BuildPatient360ResponseAsync(string term)
        {
            var all = await _patientService.GetAllAsync();
            var normTerm = Normalize(term);
            var patient = all.FirstOrDefault(p => Normalize(p.FullName).Contains(normTerm));
            if (patient == null)
                return Ok($"Não encontrei nenhum paciente com o nome **{term}**.");

            var sb = new StringBuilder();
            sb.AppendLine($"**Ficha 360º — {patient.FullName}**\n");
            sb.AppendLine($"- **Telefone:** {(string.IsNullOrWhiteSpace(patient.Phone) ? "Não cadastrado" : patient.Phone)}");
            sb.AppendLine($"- **E-mail:** {(string.IsNullOrWhiteSpace(patient.Email) ? "Não cadastrado" : patient.Email)}");
            sb.AppendLine($"- **Planos Ativos:** {(patient.ActivePlanNames.Count > 0 ? string.Join(", ", patient.ActivePlanNames) : "Nenhum plano vinculado")}");
            sb.AppendLine($"- **Próxima Aula:** {(patient.NextAppointment.HasValue ? patient.NextAppointment.Value.ToString("dd/MM/yyyy HH:mm") : "Sem agendamento futuro")}");
            sb.AppendLine($"- **Contrato:** {(patient.HasSignedContract ? "Assinado" : "Pendente de assinatura")}");
            if (patient.HasSignedContract)
                sb.AppendLine("  *Aviso: faça o download na aba Contratos e guarde uma cópia deste contrato assinado em seus arquivos profissionais.*");

            string? waUrl = BuildWhatsAppUrl(patient.Phone, $"Olá {patient.FullName.Split(' ')[0]}, tudo bem?");

            return new FlowResponse
            {
                Handled = true,
                ReplyText = sb.ToString(),
                WhatsAppUrl = waUrl,
                NavigateRoute = $"/patients/{patient.Id}",
                NavigateLabel = "Abrir Ficha (Anamnese / Contratos / Plano)",
                QuickOptions = new() { $"Evoluções de {patient.FullName}", $"Editar paciente" }
            };
        }

        private async Task<FlowResponse> HandleEditPatientAsync(string input, string norm)
        {
            switch (_step)
            {
                case "ask_name":
                    var all = await _patientService.GetAllAsync();
                    _selectedPatient = all.FirstOrDefault(p => Normalize(p.FullName).Contains(norm));
                    if (_selectedPatient == null)
                        return Ok($"Não encontrei paciente com **{input}**. Digite outro nome ou *cancelar*.");
                    _step = "ask_field";
                    return new FlowResponse
                    {
                        Handled = true,
                        ReplyText = $"Qual campo de **{_selectedPatient.FullName}** você deseja atualizar?",
                        QuickOptions = new() { "Telefone", "E-mail", "CPF", "Endereço", "Cancelar" }
                    };

                case "ask_field":
                    _correctionField = norm;
                    _step = "ask_value";
                    return Ok($"Informe o novo valor para **{input}** de **{_selectedPatient!.FullName}**:");

                case "ask_value":
                    if (_selectedPatient == null) { Reset(); return Ok("Sessão expirada."); }
                    var upd = new UpdatePatientDto
                    {
                        Id = _selectedPatient.Id,
                        FullName = _selectedPatient.FullName,
                        Phone = _selectedPatient.Phone,
                        Email = _selectedPatient.Email,
                        CPF = _selectedPatient.CPF,
                        Address = _selectedPatient.Address,
                        BirthDate = _selectedPatient.BirthDate,
                        Active = _selectedPatient.Active
                    };
                    if (_correctionField!.Contains("tel")) upd.Phone = input;
                    else if (_correctionField.Contains("mail")) upd.Email = input;
                    else if (_correctionField.Contains("cpf")) upd.CPF = input;
                    else if (_correctionField.Contains("end")) upd.Address = input;

                    await _patientService.UpdateAsync(_selectedPatient.Id, upd);
                    var pName = _selectedPatient.FullName;
                    Reset();
                    return Ok($"Cadastro de **{pName}** atualizado com sucesso (0 créditos)!");
            }
            return new FlowResponse { Handled = false };
        }

        // =========================================================================
        // FLUXO 3: AGENDA GUIADA (0 CRÉDITOS)
        // =========================================================================
        private async Task<FlowResponse> HandleCreateAppointmentAsync(string input, string norm)
        {
            switch (_step)
            {
                case "ask_patient":
                    var all = await _patientService.GetAllAsync();
                    _selectedPatient = all.FirstOrDefault(p => Normalize(p.FullName).Contains(norm));
                    if (_selectedPatient == null)
                        return Ok($"Não encontrei paciente com **{input}**. Tente outro nome ou digite *cancelar*.");
                    _step = "ask_datetime";
                    return Ok($"Qual a **data e hora** para **{_selectedPatient.FullName}**? *(Ex: `amanhã 09:30` ou `15/12 14:00`)*");

                case "ask_datetime":
                    if (!TryParsePtDateTime(input, out var dt))
                        return Ok("Não entendi a data/hora. Tente no formato `amanhã 09:30` ou `15/12/2026 14:00`.");
                    _draftStart = dt;
                    _step = "confirm";
                    return new FlowResponse
                    {
                        Handled = true,
                        ReplyText = $"**Confirmar Agendamento (0 créditos):**\n- **Paciente:** {_selectedPatient!.FullName}\n- **Data/Hora:** {_draftStart:dd/MM/yyyy} às {_draftStart:HH:mm} (50 min)",
                        QuickOptions = new() { "Confirmar agendamento", "Cancelar" }
                    };

                case "confirm":
                    if (norm.Contains("confirmar") || norm == "sim")
                    {
                        await _appointmentService.CreateAsync(new CreateAppointmentDto
                        {
                            PatientId = _selectedPatient!.Id,
                            Start = _draftStart,
                            End = _draftStart.AddMinutes(50),
                            Notes = "Agendado via SecretarIA (Automação)"
                        });
                        var name = _selectedPatient.FullName;
                        var when = _draftStart.ToString("dd/MM/yyyy HH:mm");
                        Reset();
                        return new FlowResponse
                        {
                            Handled = true,
                            ReplyText = $"Aula agendada para **{name}** em **{when}** (0 créditos)!",
                            NavigateRoute = "/agenda",
                            NavigateLabel = "Ver na Agenda"
                        };
                    }
                    Reset();
                    return Ok("Agendamento cancelado.");
            }
            return new FlowResponse { Handled = false };
        }

        // =========================================================================
        // FLUXO 4: EVOLUÇÕES (SEMANA, RESUMO IA POR PERÍODO/DATAS, DOWNLOAD, WA.ME)
        // =========================================================================
        private async Task<FlowResponse> ResolvePatientForEvolutionsAsync(string term)
        {
            var all = await _patientService.GetAllAsync();
            var normTerm = Normalize(term);
            _selectedPatient = all.FirstOrDefault(p => Normalize(p.FullName).Contains(normTerm));
            if (_selectedPatient == null)
            {
                _step = "ask_patient";
                return Ok($"Não encontrei paciente com **{term}**. Informe o nome completo:");
            }

            _loadedEvolutions = await _evolutionService.GetByPatientAsync(_selectedPatient.Id);
            _step = "choose_action";
            return new FlowResponse
            {
                Handled = true,
                ReplyText = $"Encontrei **{_loadedEvolutions.Count}** evolução(ões) na ficha de **{_selectedPatient.FullName}**. O que deseja fazer?",
                QuickOptions = new()
                {
                    "Últimas da semana",
                    "Resumo com IA",
                    "Baixar relatório",
                    "Registrar nova evolução",
                    "Cancelar"
                }
            };
        }

        private async Task<FlowResponse> HandleEvolutionsAsync(string input, string norm)
        {
            if (_step == "ask_patient")
                return await ResolvePatientForEvolutionsAsync(input);

            if (_step == "choose_action")
            {
                if (norm.Contains("semana") && !norm.Contains("resumo"))
                {
                    var week = _loadedEvolutions.Where(e => e.Date >= DateTime.Today.AddDays(-7)).OrderByDescending(e => e.Date).ToList();
                    var pName = _selectedPatient!.FullName;
                    Reset();
                    if (week.Count == 0)
                        return Ok($"Nenhuma evolução registrada na última semana para **{pName}**.");

                    var sb = new StringBuilder($"**Evoluções da última semana — {pName} (0 créditos):**\n\n");
                    foreach (var ev in week)
                        sb.AppendLine($"- **{ev.Date:dd/MM/yyyy}:** {ev.Content}");
                    return Ok(sb.ToString());
                }

                if (norm.Contains("resumo") || norm.Contains("ia"))
                {
                    _step = "choose_ai_period";
                    var recentDates = _loadedEvolutions.OrderByDescending(e => e.Date).Take(4).Select(e => e.Date.ToString("dd/MM/yyyy")).Distinct().ToList();
                    var opts = new List<string> { "Última semana", "Último mês", "Todo o histórico" };
                    opts.AddRange(recentDates);
                    return new FlowResponse
                    {
                        Handled = true,
                        ReplyText = "Qual **período ou data** você quer que a IA resuma?",
                        QuickOptions = opts
                    };
                }

                if (norm.Contains("baixar") || norm.Contains("download"))
                {
                    var sb = new StringBuilder();
                    sb.AppendLine($"RELATÓRIO DE EVOLUÇÕES CLÍNICAS — {_selectedPatient!.FullName.ToUpperInvariant()}");
                    sb.AppendLine($"Gerado em: {DateTime.Now:dd/MM/yyyy HH:mm}\n");
                    foreach (var ev in _loadedEvolutions.OrderByDescending(e => e.Date))
                        sb.AppendLine($"[{ev.Date:dd/MM/yyyy}]\n{ev.Content}\n---");

                    var fileName = $"evolucoes_{Normalize(_selectedPatient.FullName).Replace(" ", "_")}.txt";
                    Reset();
                    return new FlowResponse
                    {
                        Handled = true,
                        ReplyText = "Relatório pronto para download (0 créditos).",
                        DownloadFileName = fileName,
                        DownloadContent = sb.ToString()
                    };
                }

                if (norm.Contains("registrar") || norm.Contains("nova"))
                {
                    _step = "ask_new_content";
                    return Ok($"Pode digitar ou ditar no microfone a nova evolução de **{_selectedPatient!.FullName}**:");
                }
            }

            if (_step == "choose_ai_period")
            {
                IEnumerable<EvolutionDto> filtered = _loadedEvolutions;
                if (norm.Contains("semana")) filtered = _loadedEvolutions.Where(e => e.Date >= DateTime.Today.AddDays(-7));
                else if (norm.Contains("mes")) filtered = _loadedEvolutions.Where(e => e.Date >= DateTime.Today.AddMonths(-1));
                else if (DateTime.TryParseExact(input, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var specificDate))
                    filtered = _loadedEvolutions.Where(e => e.Date.Date == specificDate.Date);

                var list = filtered.OrderBy(e => e.Date).ToList();
                var patient = _selectedPatient!;
                Reset();

                if (list.Count == 0)
                    return Ok($"Não há evoluções no período selecionado para **{patient.FullName}**.");

                var rawContext = string.Join("\n", list.Select(e => $"[{e.Date:dd/MM/yyyy}] {e.Content}"));
                var aiResp = await _copilotService.ChatAsync(new CopilotChatRequestDto
                {
                    Message = $"Gere um relatório claro, acolhedor e objetivo de evolução clínica para enviar ao paciente/família de {patient.FullName.Split(' ')[0]} com base nestas sessões:\n{rawContext}",
                    CurrentRoute = "/secretaria"
                });

                var text = aiResp?.ReplyText ?? "Não foi possível gerar o resumo com IA no momento.";
                return new FlowResponse
                {
                    Handled = true,
                    IsAutomation = false,
                    ReplyText = text,
                    WhatsAppUrl = BuildWhatsAppUrl(patient.Phone, text)
                };
            }

            if (_step == "ask_new_content")
            {
                await _evolutionService.CreateAsync(new CreateEvolutionDto
                {
                    PatientId = _selectedPatient!.Id,
                    Date = DateTime.Today,
                    Content = input
                });
                var name = _selectedPatient.FullName;
                Reset();
                return Ok($"Evolução registrada no prontuário de **{name}** (0 créditos)!");
            }

            return new FlowResponse { Handled = false };
        }

        // =========================================================================
        // FLUXO 5: ESTOQUE / PRODUTOS (CRU — 0 CRÉDITOS)
        // =========================================================================
        private async Task<FlowResponse> BuildStockSummaryResponseAsync()
        {
            var products = await _productService.GetAllAsync();
            if (products.Count == 0)
            {
                return new FlowResponse
                {
                    Handled = true,
                    ReplyText = "Nenhum produto cadastrado no estoque ainda.",
                    QuickOptions = new() { "Cadastrar produto" },
                    NavigateRoute = "/finance?tab=products",
                    NavigateLabel = "Abrir Estoque"
                };
            }

            var sb = new StringBuilder($"**Estoque Atual ({products.Count} produtos — 0 créditos):**\n\n");
            foreach (var p in products.Take(12))
            {
                var alert = p.StockQuantity <= p.MinStockAlert ? " *(Estoque baixo)*" : "";
                sb.AppendLine($"- **{p.Name}** — R$ {p.SalePrice:N2} • Qtd: **{p.StockQuantity}**{alert}");
            }

            return new FlowResponse
            {
                Handled = true,
                ReplyText = sb.ToString(),
                QuickOptions = new() { "Cadastrar produto" },
                NavigateRoute = "/finance?tab=products",
                NavigateLabel = "Gerenciar Estoque"
            };
        }

        private async Task<FlowResponse> HandleCreateProductAsync(string input, string norm)
        {
            switch (_step)
            {
                case "ask_name":
                    _draftProduct.Name = input;
                    _step = "ask_price";
                    return Ok($"Qual o **preço de venda** de **{input}**? *(Ex: `45,00`)*");

                case "ask_price":
                    if (!decimal.TryParse(input.Replace("R$", "").Replace(" ", "").Replace(",", "."), NumberStyles.Any, CultureInfo.InvariantCulture, out var price))
                        return Ok("Informe um valor numérico válido (ex: `45,00`).");
                    _draftProduct.SalePrice = price;
                    _step = "ask_qty";
                    return Ok("Qual a **quantidade inicial** em estoque? *(Ex: `10`)*");

                case "ask_qty":
                    if (!int.TryParse(Regex.Replace(input, "[^0-9]", ""), out var qty)) qty = 1;
                    _draftProduct.StockQuantity = qty;
                    _draftProduct.MinStockAlert = 3;
                    await _productService.CreateAsync(_draftProduct);
                    var prodName = _draftProduct.Name;
                    Reset();
                    return new FlowResponse
                    {
                        Handled = true,
                        ReplyText = $"Produto **{prodName}** (R$ {_draftProduct.SalePrice:N2} • Qtd: {qty}) cadastrado no estoque (0 créditos)!",
                        NavigateRoute = "/finance?tab=products",
                        NavigateLabel = "Ver no Estoque"
                    };
            }
            return new FlowResponse { Handled = false };
        }

        // =========================================================================
        // HELPERS
        // =========================================================================
        private static FlowResponse Ok(string text) => new() { Handled = true, ReplyText = text, IsAutomation = true };

        private static bool MatchesAny(string normalized, params string[] keywords) =>
            keywords.Any(k => normalized.Contains(Normalize(k)));

        private static string ExtractTargetName(string original, string[] prefixes)
        {
            var norm = Normalize(original);
            foreach (var p in prefixes)
            {
                var np = Normalize(p);
                var idx = norm.IndexOf(np, StringComparison.Ordinal);
                if (idx >= 0)
                {
                    var rest = original[(idx + p.Length)..].Trim(' ', ':', '-', '?', '.');
                    if (!string.IsNullOrWhiteSpace(rest)) return rest;
                }
            }
            return string.Empty;
        }

        private static string? BuildWhatsAppUrl(string? phone, string text)
        {
            var digits = Regex.Replace(phone ?? string.Empty, "[^0-9]", "");
            if (digits.Length < 10) return null;
            if (!digits.StartsWith("55")) digits = "55" + digits;
            return $"https://wa.me/{digits}?text={Uri.EscapeDataString(text)}";
        }

        private static bool TryParsePtDateTime(string input, out DateTime result)
        {
            result = default;
            var norm = Normalize(input);
            var baseDate = DateTime.Today;
            if (norm.Contains("amanha")) baseDate = DateTime.Today.AddDays(1);
            else if (norm.Contains("hoje")) baseDate = DateTime.Today;
            else
            {
                var dm = Regex.Match(input, @"(\d{1,2})/(\d{1,2})(?:/(\d{2,4}))?");
                if (dm.Success)
                {
                    var d = int.Parse(dm.Groups[1].Value);
                    var m = int.Parse(dm.Groups[2].Value);
                    var y = dm.Groups[3].Success ? int.Parse(dm.Groups[3].Value) : DateTime.Today.Year;
                    if (y < 100) y += 2000;
                    baseDate = new DateTime(y, m, d);
                }
            }

            var hm = Regex.Match(input, @"(\d{1,2})[:h](\d{2})?");
            if (!hm.Success) return false;
            var h = int.Parse(hm.Groups[1].Value);
            var min = hm.Groups[2].Success ? int.Parse(hm.Groups[2].Value) : 0;
            if (h is < 0 or > 23 || min is < 0 or > 59) return false;

            result = baseDate.AddHours(h).AddMinutes(min);
            return true;
        }

        public static string Normalize(string text)
        {
            var formD = (text ?? string.Empty).Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
            var sb = new StringBuilder(formD.Length);
            foreach (var c in formD)
            {
                if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark)
                    sb.Append(c);
            }
            return sb.ToString().Normalize(NormalizationForm.FormC);
        }
    }
}
