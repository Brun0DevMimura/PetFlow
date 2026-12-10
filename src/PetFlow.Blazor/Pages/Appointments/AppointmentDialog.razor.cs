using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PetFlow.Blazor.Models;
using PetFlow.Blazor.Services;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Appointments;
using PetFlow.Shared.DTOs.Patients;
using PetFlow.Shared.DTOs.Auth;
using PetFlow.Shared.DTOs.Operations;
using PetFlow.Shared.Utils;
using Microsoft.AspNetCore.Components.Authorization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Claims;

namespace PetFlow.Blazor.Pages.Appointments
{
    public partial class AppointmentDialog : ComponentBase
    {
        [Inject] private IPatientService PatientService { get; set; } = null!;
        [Inject] private ClientSettingsService SettingsService { get; set; } = null!;
        [Inject] private IMessageTemplateService MessageService { get; set; } = null!;
        [Inject] private NavigationManager NavManager { get; set; } = null!;
        [Inject] private ISnackbar Snackbar { get; set; } = null!;
        [Inject] private IJSRuntime JS { get; set; } = null!;
        [Inject] private IAuthService AuthService { get; set; } = null!;
        [Inject] private IAnamnesisService AnamnesisService { get; set; } = null!;
        [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = null!;
        [Inject] private HttpClient Http { get; set; } = null!;
        [Inject] private IOperationsService OperationsService { get; set; } = null!;

        [Parameter] public bool IsOpen { get; set; }
        [Parameter] public EventCallback<bool> IsOpenChanged { get; set; }
        [Parameter] public CreateAppointmentDto Model { get; set; } = new();
        [Parameter] public UpdateAppointmentDto? UpdateModel { get; set; }
        [Parameter] public List<PatientDto> Patients { get; set; } = new();
        [Parameter] public bool IsEdit { get; set; } = false;
        [Parameter] public EventCallback<AppointmentForm> OnCreate { get; set; }
        [Parameter] public EventCallback<UpdateAppointmentDto> OnUpdate { get; set; }
        [Parameter] public EventCallback<Guid> OnEvolve { get; set; }
        [Parameter] public EventCallback<AppointmentDto> OnCopy { get; set; }
        [Parameter] public EventCallback<DeleteAppointmentArgs> OnDelete { get; set; }
        [Parameter] public EventCallback OnClose { get; set; }

        private Guid selectedPatientId;
        private string? selectedProfessionalId;
        private List<TeamMemberDto> professionals = new();
        private string currentUserId = "";
        private bool isSaving = false;

        private string dateString = "";
        private string startTimeString = "";
        private string endTimeString = "";
        private string? notes;
        private bool isInternalAdjustment = false;
        private AppointmentStatus status = AppointmentStatus.Scheduled;

        // Onda 5: CAD-06 (Serviços) & APT-08 (Home Care Pro)
        private List<ServiceTypeDto> serviceTypes = new();
        private Guid? selectedServiceTypeId;
        private decimal? servicePrice;
        private bool isHomeCare = false;
        private string? homeCareAddress;
        private decimal? homeCareDistanceKm;
        private decimal? homeCareTravelCost;
        private bool isEstimatingDistance = false;
        private string? homeCareDistanceMessage;
        private decimal tenantCostPerKm = 0m;
        private decimal tenantFixedFee = 0m;
        private string? clinicAddress;

        // Recurrence State
        private bool isRecurrent = false;
        private DateTime? recurrenceEnd;
        private List<DayOfWeek> selectedDays = new();

        // Quick Patient Registration State
        private bool isNewPatient = false;
        private CreatePatientDto newPatientModel = new();
        private PatientDto? tempCreatedPatient;

        private List<PatientDto> AvailablePatients
        {
            get
            {
                if (tempCreatedPatient != null && !Patients.Any(p => p.Id == tempCreatedPatient.Id))
                {
                    return new List<PatientDto>(Patients) { tempCreatedPatient };
                }
                return Patients;
            }
        }

        private bool isExternalEvent = false;
        private bool sendWhatsAppOnSave = false;
        
        // Recurring appointment edit state
        private bool isRecurringAppointment = false;
        private int seriesCount = 1;
        private string editScope = "THIS"; // "THIS" or "ALL"
        
        // Delete confirmation state
        private bool showDeleteConfirmation = false;
        private string deleteScope = "THIS"; // "THIS" or "ALL"
        
        // Post-sales confirmation state
        private bool showPostSalesConfirmation = false;
        private AppointmentStatus previousStatus = AppointmentStatus.Scheduled;

        private bool IsEditFromAppointment => IsEdit;

        private void ToggleDay(DayOfWeek day)
        {
            if (selectedDays.Contains(day))
                selectedDays.Remove(day);
            else
                selectedDays.Add(day);
        }

        private void DecrementRescheduledCount()
        {
            if (UpdateModel != null && UpdateModel.RescheduledCount > 0)
            {
                UpdateModel.RescheduledCount--;
                if (UpdateModel.RescheduledCount == 0)
                {
                    UpdateModel.OriginalStart = null;
                    UpdateModel.RescheduledAt = null;
                }
                isInternalAdjustment = true;
                StateHasChanged();
                Snackbar.Add("1 remarcação estornada da contagem. Salve as alterações para confirmar.", Severity.Info);
            }
        }

        private bool _lastIsOpen = false;

        protected override void OnParametersSet()
        {
            if (IsOpen && !_lastIsOpen)
            {
                isSaving = false;
                isInternalAdjustment = false;
                tempCreatedPatient = null;
                newPatientModel = new();
                if (IsEdit && UpdateModel != null)
                {
                    selectedPatientId = UpdateModel.PatientId;
                    selectedProfessionalId = UpdateModel.ProfessionalId;
                    dateString = UpdateModel.Start.ToString("yyyy-MM-dd");
                    startTimeString = UpdateModel.Start.ToString("HH:mm");
                    endTimeString = UpdateModel.End.ToString("HH:mm");
                    notes = UpdateModel.Notes;
                    status = UpdateModel.Status;
                    previousStatus = UpdateModel.Status; // Track initial status
                    selectedServiceTypeId = UpdateModel.ServiceTypeId;
                    servicePrice = UpdateModel.ServicePrice;
                    isHomeCare = UpdateModel.IsHomeCare;
                    homeCareAddress = UpdateModel.HomeCareAddress;
                    homeCareDistanceKm = UpdateModel.HomeCareDistanceKm;
                    homeCareTravelCost = UpdateModel.HomeCareTravelCost;
                    homeCareDistanceMessage = null;
                    isNewPatient = false;
                    isExternalEvent = !string.IsNullOrEmpty(UpdateModel.ExternalEventId);

                    // Check if this is a recurring appointment
                    isRecurringAppointment = UpdateModel.RecurrenceGroupId.HasValue;
                    if (isRecurringAppointment)
                    {
                        _ = LoadRecurrenceSeriesCount(UpdateModel.Id);
                    }

                    isRecurrent = false;
                    selectedDays.Clear();
                    recurrenceEnd = null;
                }
                else
                {
                    selectedPatientId = Model.PatientId;
                    selectedProfessionalId = Model.ProfessionalId;
                    dateString = Model.Start.ToString("yyyy-MM-dd");
                    startTimeString = Model.Start.ToString("HH:mm");
                    endTimeString = Model.End.ToString("HH:mm");
                    notes = Model.Notes;
                    status = AppointmentStatus.Scheduled;
                    selectedServiceTypeId = Model.ServiceTypeId;
                    servicePrice = Model.ServicePrice;
                    isHomeCare = Model.IsHomeCare;
                    homeCareAddress = Model.HomeCareAddress;
                    homeCareDistanceKm = Model.HomeCareDistanceKm;
                    homeCareTravelCost = Model.HomeCareTravelCost;
                    homeCareDistanceMessage = null;
                    isExternalEvent = false;

                    if (selectedPatientId != Guid.Empty || Model.PatientId != Guid.Empty) isNewPatient = false;

                    isRecurrent = false;
                    selectedDays.Clear();
                    recurrenceEnd = null;
                }
                sendWhatsAppOnSave = false;
                
                // Load professionals and set default if needed
                _ = LoadProfessionalsAndSetDefault();
                _ = LoadWave5DataAsync();
            }
            _lastIsOpen = IsOpen;
        }

        private async Task LoadWave5DataAsync()
        {
            try
            {
                if (serviceTypes.Count == 0)
                {
                    serviceTypes = await OperationsService.GetServiceTypesAsync();
                }

                var hcSettings = await OperationsService.GetHomeCareSettingsAsync();
                if (hcSettings != null)
                {
                    tenantCostPerKm = hcSettings.HomeCareCostPerKm;
                    tenantFixedFee = hcSettings.HomeCareFixedFee;
                    clinicAddress = hcSettings.ClinicFullAddress;
                }

                StateHasChanged();
            }
            catch { }
        }

        private void OnServiceTypeChanged(ChangeEventArgs e)
        {
            var raw = e.Value?.ToString();
            if (Guid.TryParse(raw, out var id))
            {
                selectedServiceTypeId = id;
                var st = serviceTypes.FirstOrDefault(s => s.Id == id);
                if (st != null)
                {
                    servicePrice = st.DefaultPrice;
                    if (TimeSpan.TryParse(startTimeString, out var startTs))
                    {
                        endTimeString = startTs.Add(TimeSpan.FromMinutes(st.DefaultDurationMinutes)).ToString(@"hh\:mm");
                    }
                    if (st.IsHomeCareDefault && !isHomeCare)
                    {
                        isHomeCare = true;
                        FillAddressFromSelectedPatient();
                    }
                }
            }
            else
            {
                selectedServiceTypeId = null;
            }
        }

        private void OnHomeCareToggled()
        {
            if (isHomeCare && string.IsNullOrWhiteSpace(homeCareAddress))
            {
                FillAddressFromSelectedPatient();
            }
        }

        private void FillAddressFromSelectedPatient()
        {
            var patient = AvailablePatients.FirstOrDefault(p => p.Id == selectedPatientId);
            if (patient == null) return;

            var parts = new[] { patient.Address, patient.Number, patient.Neighborhood, patient.City, patient.UF }
                .Where(x => !string.IsNullOrWhiteSpace(x))
                .ToArray();

            if (parts.Length > 0)
            {
                homeCareAddress = string.Join(", ", parts);
            }
        }

        private void RecalculateManualTravelCost()
        {
            if (homeCareDistanceKm.HasValue && (tenantCostPerKm > 0 || tenantFixedFee > 0))
            {
                homeCareTravelCost = HomeCareHelper.CalculateTravelCost(homeCareDistanceKm, tenantCostPerKm, tenantFixedFee, roundTrip: true);
            }
        }

        private async Task EstimateHomeCareDistance()
        {
            if (string.IsNullOrWhiteSpace(homeCareAddress)) return;
            isEstimatingDistance = true;
            homeCareDistanceMessage = null;
            StateHasChanged();

            try
            {
                var resp = await OperationsService.EstimateHomeCareDistanceAsync(new HomeCareDistanceRequestDto
                {
                    DestinationAddress = homeCareAddress,
                    RoundTrip = true
                });

                if (resp != null)
                {
                    homeCareDistanceMessage = resp.Message;
                    if (resp.Success && resp.DistanceKm.HasValue)
                    {
                        homeCareDistanceKm = resp.DistanceKm.Value;
                        homeCareTravelCost = resp.EstimatedTravelCost;
                    }
                }
            }
            catch
            {
                homeCareDistanceMessage = "Erro ao calcular distância. Você pode preencher manualmente.";
            }
            finally
            {
                isEstimatingDistance = false;
                StateHasChanged();
            }
        }

        private async Task LoadProfessionalsAndSetDefault()
        {
            try 
            {
                var authState = await AuthStateProvider.GetAuthenticationStateAsync();
                var user = authState.User;
                currentUserId = user.FindFirst(c => c.Type == ClaimTypes.NameIdentifier)?.Value ?? "";
                
                // Only load if empty to avoid reloading every time
                if (professionals.Count == 0)
                {
                    var team = await AuthService.GetTeam();
                    // Filter: Only Admin and Professional can receive appointments
                    professionals = team.Where(m => m.Roles.Contains("Admin") || m.Roles.Contains("Professional")).ToList();
                }

                if (string.IsNullOrEmpty(selectedProfessionalId))
                {
                    // Auto-select self if valid professional/admin, but keep it editable
                    if (!string.IsNullOrEmpty(currentUserId) && professionals.Any(p => p.Id == currentUserId))
                    {
                        selectedProfessionalId = currentUserId;
                    }
                }
                StateHasChanged();
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading professionals: {ex.Message}");
            }
        }

        private async Task Cancel()
        {
            await OnClose.InvokeAsync();
        }

        private async Task Submit()
        {
            if (isSaving) return;

            try
            {
                isSaving = true;
                StateHasChanged();

                if (isNewPatient)
                {
                    if (string.IsNullOrWhiteSpace(newPatientModel.FullName) || string.IsNullOrWhiteSpace(newPatientModel.Phone))
                    {
                        Snackbar.Add($"Preencha o nome e o telefone do novo {SettingsService.GetPatientLabel().ToLower()}.", Severity.Warning);
                        return;
                    }
                    var success = await RegisterPatientOnly();
                    if (!success) return;
                }
                else if (selectedPatientId == Guid.Empty)
                {
                    Snackbar.Add($"Selecione um {SettingsService.GetPatientLabel().ToLower()}", Severity.Warning);
                    return;
                }

                if (string.IsNullOrEmpty(selectedProfessionalId))
                {
                    Snackbar.Add("Selecione um profissional.", Severity.Warning);
                    return;
                }

                if (DateTime.TryParse(dateString, out var date) &&
                    TimeSpan.TryParse(startTimeString, out var start) &&
                    TimeSpan.TryParse(endTimeString, out var end))
                {
                    var startDateTime = date.Add(start);
                    var endDateTime = date.Add(end);

                    if (IsEdit && UpdateModel != null)
                    {
                        // Check if status changed to Completed
                        if (previousStatus != AppointmentStatus.Completed && status == AppointmentStatus.Completed)
                        {
                            // Show post-sales confirmation modal
                            showPostSalesConfirmation = true;
                            return; // Don't submit yet, wait for user choice
                        }
                        
                        UpdateModel.PatientId = selectedPatientId;
                        UpdateModel.ProfessionalId = selectedProfessionalId;
                        UpdateModel.Start = startDateTime;
                        UpdateModel.End = endDateTime;
                        UpdateModel.Notes = notes;
                        UpdateModel.Status = status;
                        UpdateModel.IsInternalAdjustment = isInternalAdjustment;
                        UpdateModel.EditScope = isRecurringAppointment ? editScope : null;
                        UpdateModel.ServiceTypeId = selectedServiceTypeId;
                        UpdateModel.ServicePrice = servicePrice;
                        UpdateModel.IsHomeCare = isHomeCare;
                        UpdateModel.HomeCareAddress = isHomeCare ? homeCareAddress : null;
                        UpdateModel.HomeCareDistanceKm = isHomeCare ? homeCareDistanceKm : null;
                        UpdateModel.HomeCareTravelCost = isHomeCare ? homeCareTravelCost : null;
                        await OnUpdate.InvokeAsync(UpdateModel);
                    }
                    else
                    {
                        if (isRecurrent)
                        {
                            if (recurrenceEnd == null || recurrenceEnd <= startDateTime.Date)
                            {
                                Snackbar.Add("Data final da recorrência inválida.", Severity.Warning);
                                return;
                            }
                            if (!selectedDays.Any())
                            {
                                Snackbar.Add("Selecione os dias da semana para repetição.", Severity.Warning);
                                return;
                            }
                        }

                        var form = new AppointmentForm
                        {
                            PatientId = selectedPatientId,
                            ProfessionalId = selectedProfessionalId,
                            Start = startDateTime,
                            End = endDateTime,
                            Notes = notes,
                            IsRecurrent = isRecurrent,
                            RecurrenceEnd = recurrenceEnd,
                            SelectedDays = new List<DayOfWeek>(selectedDays),
                            ServiceTypeId = selectedServiceTypeId,
                            ServicePrice = servicePrice,
                            IsHomeCare = isHomeCare,
                            HomeCareAddress = isHomeCare ? homeCareAddress : null,
                            HomeCareDistanceKm = isHomeCare ? homeCareDistanceKm : null,
                            HomeCareTravelCost = isHomeCare ? homeCareTravelCost : null
                        };

                        await OnCreate.InvokeAsync(form);
                        
                        if (sendWhatsAppOnSave)
                        {
                            await SendWhatsApp();
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Erro ao salvar: {ex.Message}", Severity.Error);
            }
            finally
            {
                isSaving = false;
                StateHasChanged();
            }
        }

        private async Task<bool> RegisterPatientOnly()
        {
            if (string.IsNullOrWhiteSpace(newPatientModel.FullName) || string.IsNullOrWhiteSpace(newPatientModel.Phone))
            {
                Snackbar.Add($"Preencha o nome e o telefone do novo {SettingsService.GetPatientLabel().ToLower()}.", Severity.Warning);
                return false;
            }

            try
            {
                var createdPatientId = await PatientService.CreateAsync(newPatientModel);
                selectedPatientId = createdPatientId;
                
                tempCreatedPatient = new PatientDto 
                { 
                    Id = createdPatientId, 
                    FullName = newPatientModel.FullName,
                    Phone = newPatientModel.Phone,
                    Active = true 
                };

                isNewPatient = false;
                newPatientModel = new();
                Snackbar.Add($"{SettingsService.GetPatientLabel()} cadastrado com sucesso!", Severity.Success);
                return true;
            }
            catch (Exception ex)
            {
                Snackbar.Add(ex.Message, Severity.Error);
                return false;
            }
        }

        private async Task Delete()
        {
            if (IsEdit && UpdateModel != null)
            {
                if (isRecurringAppointment)
                {
                    deleteScope = "THIS"; // Reset to default
                    showDeleteConfirmation = true;
                    return;
                }
                
                // For non-recurring, just confirm before
                var confirmed = await JS.InvokeAsync<bool>("confirm", "Tem certeza que deseja excluir este agendamento?");
                if (confirmed)
                {
                    await OnDelete.InvokeAsync(new DeleteAppointmentArgs { Id = UpdateModel.Id });
                }
            }
        }

        private async Task ConfirmDelete()
        {
            if (UpdateModel != null)
            {
                await OnDelete.InvokeAsync(new DeleteAppointmentArgs 
                { 
                    Id = UpdateModel.Id, 
                    Scope = isRecurringAppointment ? deleteScope : null 
                });
                showDeleteConfirmation = false;
            }
        }

        private void CancelDelete()
        {
            showDeleteConfirmation = false;
        }

        private async Task Evolve()
        {
            if (selectedPatientId != Guid.Empty)
            {
                await OnEvolve.InvokeAsync(selectedPatientId);
            }
        }

        private async Task SendWhatsApp()
        {
            if (selectedPatientId == Guid.Empty) return;

            var patient = Patients.FirstOrDefault(p => p.Id == selectedPatientId);
            if (patient == null || string.IsNullOrWhiteSpace(patient.Phone))
            {
                Snackbar.Add($"{SettingsService.GetPatientLabel()} sem telefone cadastrado.", Severity.Warning);
                return;
            }

            try
            {
                var templates = await MessageService.GetAllAsync();
                var template = templates.FirstOrDefault(t => t.Status == status);
                
                var content = !string.IsNullOrWhiteSpace(template?.Content) 
                    ? template.Content 
                    : GetDefaultTemplate(status);

                if (DateTime.TryParse(dateString, out var date) &&
                    TimeSpan.TryParse(startTimeString, out var start) &&
                    TimeSpan.TryParse(endTimeString, out var end))
                {
                    var startDateTime = date.Add(start);
                    var endDateTime = date.Add(end);
                    var profName = professionals.FirstOrDefault(p => p.Id == selectedProfessionalId)?.FullName ?? "Equipe";

                    var calLink = Shared.Utils.CalendarLinkGenerator.GenerateGoogleCalendarLink(
                        $"{SettingsService.GetAppointmentLabel()} - {SettingsService.AppTitle}",
                        startDateTime,
                        endDateTime,
                        $"Profissional: {profName}\nNotas: {notes}",
                        SettingsService.AppTitle
                    );

                    content = content.Replace("{NomePaciente}", patient.FullName);
                    content = content.Replace("{Data}", startDateTime.ToString("dd/MM/yyyy"));
                    content = content.Replace("{Hora}", startDateTime.ToString("HH:mm"));
                    content = content.Replace("{Clinica}", SettingsService.AppTitle);
                    content = content.Replace("{Profissional}", profName);
                    content = content.Replace("{GoogleMaps}", SettingsService.ClinicGoogleMapsUrl ?? "");
                    content = content.Replace("{LinkAvaliacao}", SettingsService.ClinicGoogleReviewUrl ?? SettingsService.ClinicGoogleMapsUrl ?? "");
                    content = content.Replace("{LinkAgenda}", calLink);

                    if (content.Contains("{LinkAnamnese}"))
                    {
                        var token = await AnamnesisService.GenerateTokenAsync(selectedPatientId);
                        var anamneseUrl = $"{NavManager.BaseUri}anamnese/preencher/{token}";
                        content = content.Replace("{LinkAnamnese}", anamneseUrl);
                    }

                    var phone = new string(patient.Phone.Where(char.IsDigit).ToArray());
                    if (!phone.StartsWith("55") && phone.Length >= 10) phone = "55" + phone;

                    await AuthService.LogUiEventAsync("SendMessage", "Appointment", UpdateModel?.Id.ToString(), $"Mensagem de {status} enviada para o paciente {patient.FullName} via WhatsApp.");
                    await JS.InvokeVoidAsync("openWhatsApp", phone, content);
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine(ex);
                Snackbar.Add("Erro ao gerar link do WhatsApp", Severity.Error);
            }
        }

        private string GetDefaultTemplate(AppointmentStatus status)
        {
            return status switch
            {
                AppointmentStatus.Scheduled => 
                    $"Olá {{NomePaciente}}! 👋\n\n" +
                    $"Seu agendamento na {SettingsService.AppTitle} foi realizado com sucesso! ✨\n\n" +
                    $"📅 {{Data}} às {{Hora}}\n" +
                    $"👤 Profissional: {{Profissional}}\n\n" +
                    $"Para agilizarmos seu atendimento, por favor preencha sua ficha de anamnese antes de vir:\n{{LinkAnamnese}}\n\n" +
                    $"📍 Localização: {{GoogleMaps}}\n\n" +
                    $"Adicione ao seu calendário: {{LinkAgenda}}\n\n" +
                    $"Até logo! 😊",

                AppointmentStatus.AwaitingConfirmation => 
                    $"Olá {{NomePaciente}}! 😊\n\n" +
                    $"Passando para lembrar do seu atendimento agendado para amanhã, {{Data}} às {{Hora}}, com {{Profissional}} na {SettingsService.AppTitle}.\n\n" +
                    $"Podemos confirmar sua presença? ✅\n\n" +
                    $"📍 Veja como chegar: {{GoogleMaps}}\n\n" +
                    $"Aguardo seu retorno! ✨",

                AppointmentStatus.Confirmed => 
                    $"Tudo certo, {{NomePaciente}}! 👍\n\n" +
                    $"Sua presença está confirmada para o dia {{Data}} às {{Hora}}. Ficamos muito felizes em receber você!\n\n" +
                    $"📍 Endereço: {{GoogleMaps}}\n\n" +
                    $"Até breve! 👋😊",

                AppointmentStatus.Canceled => 
                    $"Olá {{NomePaciente}}. ⚠️\n\n" +
                    $"Confirmamos o cancelamento do seu agendamento previsto para o dia {{Data}}.\n\n" +
                    $"Caso deseje reagendar para outro dia ou horário, estamos à total disposição para te ajudar! 📅✨",

                AppointmentStatus.Completed => 
                    $"Olá {{NomePaciente}}! 😊\n\n" +
                    $"Passando para agradecer pela visita de hoje à {SettingsService.AppTitle}. Esperamos que tenha tido uma ótima experiência!\n\n" +
                    $"Sua avaliação é muito importante para nós. Se puder, deixe seu comentário no link abaixo:\n{{LinkAvaliacao}} 🙏\n\n" +
                    $"Até a próxima! ✨👋",

                AppointmentStatus.Absent =>
                    $"Olá {{NomePaciente}}! Sentimos sua falta hoje na {SettingsService.AppTitle}. ⚠️\n\n" +
                    $"Conforme a política do estúdio, a ausência sem aviso prévio consome a aula reservada.\n\n" +
                    $"Caso deseje agendar uma reposição ou seu próximo horário, estamos à total disposição! 📅✨",

                AppointmentStatus.Rescheduled =>
                    $"Olá {{NomePaciente}}! 🔄\n\n" +
                    $"Confirmamos a remarcação do seu agendamento para o dia {{Data}} às {{Hora}} com {{Profissional}} na {SettingsService.AppTitle}.\n\n" +
                    $"Qualquer dúvida estamos à disposição! ✨👋",

                _ => ""
            };
        }

        private async Task LoadRecurrenceSeriesCount(Guid appointmentId)
        {
            try
            {
                var response = await Http.GetAsync($"api/appointments/{appointmentId}/recurrence-count");
                if (response.IsSuccessStatusCode)
                {
                    seriesCount = await response.Content.ReadFromJsonAsync<int>();
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Error loading recurrence count: {ex.Message}");
                seriesCount = 1;
            }
        }

        private async Task ConfirmPostSales()
        {
            showPostSalesConfirmation = false;
            
            // Send WhatsApp message first
            await SendWhatsApp();
            
            // Then update the appointment
            if (UpdateModel != null)
            {
                if (DateTime.TryParse(dateString, out var date) &&
                    TimeSpan.TryParse(startTimeString, out var start) &&
                    TimeSpan.TryParse(endTimeString, out var end))
                {
                    var startDateTime = date.Add(start);
                    var endDateTime = date.Add(end);
                    
                    UpdateModel.PatientId = selectedPatientId;
                    UpdateModel.ProfessionalId = selectedProfessionalId;
                    UpdateModel.Start = startDateTime;
                    UpdateModel.End = endDateTime;
                    UpdateModel.Notes = notes;
                    UpdateModel.Status = status;
                    UpdateModel.IsInternalAdjustment = isInternalAdjustment;
                    UpdateModel.EditScope = isRecurringAppointment ? editScope : null;
                    UpdateModel.ServiceTypeId = selectedServiceTypeId;
                    UpdateModel.ServicePrice = servicePrice;
                    UpdateModel.IsHomeCare = isHomeCare;
                    UpdateModel.HomeCareAddress = isHomeCare ? homeCareAddress : null;
                    UpdateModel.HomeCareDistanceKm = isHomeCare ? homeCareDistanceKm : null;
                    UpdateModel.HomeCareTravelCost = isHomeCare ? homeCareTravelCost : null;
                    try
                    {
                        isSaving = true;
                        StateHasChanged();
                        await OnUpdate.InvokeAsync(UpdateModel);
                    }
                    finally
                    {
                        isSaving = false;
                        StateHasChanged();
                    }
                }
            }
        }

        private async Task CancelPostSales()
        {
            showPostSalesConfirmation = false;
            
            // Just update the appointment without sending message
            if (UpdateModel != null)
            {
                if (DateTime.TryParse(dateString, out var date) &&
                    TimeSpan.TryParse(startTimeString, out var start) &&
                    TimeSpan.TryParse(endTimeString, out var end))
                {
                    var startDateTime = date.Add(start);
                    var endDateTime = date.Add(end);
                    
                    UpdateModel.PatientId = selectedPatientId;
                    UpdateModel.ProfessionalId = selectedProfessionalId;
                    UpdateModel.Start = startDateTime;
                    UpdateModel.End = endDateTime;
                    UpdateModel.Notes = notes;
                    UpdateModel.Status = status;
                    UpdateModel.IsInternalAdjustment = isInternalAdjustment;
                    UpdateModel.EditScope = isRecurringAppointment ? editScope : null;
                    UpdateModel.ServiceTypeId = selectedServiceTypeId;
                    UpdateModel.ServicePrice = servicePrice;
                    UpdateModel.IsHomeCare = isHomeCare;
                    UpdateModel.HomeCareAddress = isHomeCare ? homeCareAddress : null;
                    UpdateModel.HomeCareDistanceKm = isHomeCare ? homeCareDistanceKm : null;
                    UpdateModel.HomeCareTravelCost = isHomeCare ? homeCareTravelCost : null;
                    try
                    {
                        isSaving = true;
                        StateHasChanged();
                        await OnUpdate.InvokeAsync(UpdateModel);
                    }
                    finally
                    {
                        isSaving = false;
                        StateHasChanged();
                    }
                }
            }
        }

        private async Task SendWhatsAppToProfessionalAsync()
        {
            var prof = professionals.FirstOrDefault(p => p.Id == selectedProfessionalId);
            if (prof == null)
            {
                Snackbar.Add("Selecione um profissional primeiro.", Severity.Warning);
                return;
            }

            var patient = AvailablePatients.FirstOrDefault(p => p.Id == selectedPatientId);
            var patientName = patient?.FullName ?? UpdateModel?.PatientName ?? "paciente";
            var msg = $"Olá {prof.FullName.Split(' ')[0]}! Sobre o atendimento de {patientName} em {dateString} às {startTimeString}: ";
            var encoded = Uri.EscapeDataString(msg);

            var digits = new string((prof.PhoneNumber ?? "").Where(char.IsDigit).ToArray());
            if (!string.IsNullOrWhiteSpace(digits))
            {
                if (!digits.StartsWith("55") && digits.Length <= 11) digits = "55" + digits;
                await JS.InvokeVoidAsync("open", $"https://api.whatsapp.com/send?phone={digits}&text={encoded}", "_blank");
            }
            else
            {
                await JS.InvokeVoidAsync("open", $"https://api.whatsapp.com/send?text={encoded}", "_blank");
                Snackbar.Add("WhatsApp aberto com a mensagem pronta! (Dica: cadastre o telefone do profissional em Minha Equipe para abrir direto na conversa).", Severity.Info);
            }
        }

        private async Task Copy()
        {
            if (UpdateModel != null)
            {
                var appt = new AppointmentDto
                {
                    Id = UpdateModel.Id,
                    PatientId = selectedPatientId,
                    ProfessionalId = selectedProfessionalId,
                    Start = UpdateModel.Start,
                    End = UpdateModel.End,
                    Notes = notes,
                    PatientName = UpdateModel.PatientName ?? "",
                    Status = status
                };
                await OnCopy.InvokeAsync(appt);
                await Cancel();
            }
        }
    }
}
