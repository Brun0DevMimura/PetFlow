using Microsoft.AspNetCore.Components;
using Microsoft.JSInterop;
using PetFlow.Blazor.Models;
using PetFlow.Blazor.Services;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Appointments;
using PetFlow.Shared.DTOs.Patients;
using PetFlow.Shared.DTOs.Schedule;
using PetFlow.Shared.DTOs.External;
using PetFlow.Shared.DTOs.Auth;
using PetFlow.Shared.DTOs.Operations;
using Microsoft.AspNetCore.Components.Authorization;
using System.Security.Claims;

namespace PetFlow.Blazor.Pages.Appointments
{
    public partial class Index : ComponentBase, IDisposable
    {
        private DotNetObjectReference<Index>? _dotNetRef;
        [Inject] private ClientSettingsService SettingsService { get; set; } = null!;
        [Inject] private IAppointmentService AppointmentService { get; set; } = null!;
        [Inject] private IScheduleService ScheduleService { get; set; } = null!;
        [Inject] private IBrazilHolidayService HolidayService { get; set; } = null!;
        [Inject] private IPatientService PatientService { get; set; } = null!;
        [Inject] private ISnackbar Snackbar { get; set; } = null!;
        [Inject] private IJSRuntime JSRuntime { get; set; } = null!;
        [Inject] private IAuthService AuthService { get; set; } = null!;
        [Inject] private AuthenticationStateProvider AuthStateProvider { get; set; } = null!;
        [Inject] private NavigationManager NavManager { get; set; } = null!;
        [Inject] private IOperationsService OperationsService { get; set; } = null!;

        [Parameter]
        [SupplyParameterFromQuery(Name = "view")]
        public string? QueryView { get; set; }

        [Parameter]
        [SupplyParameterFromQuery(Name = "date")]
        public string? QueryDate { get; set; }

        [Parameter]
        [SupplyParameterFromQuery(Name = "action")]
        public string? QueryAction { get; set; }

        // State fields
        private List<AppointmentDto> appointments = new();
        private List<AppointmentDto> _allAppointmentsCached = new(); // Raw data
        private List<PatientDto> patients = new();
        private List<BlockedDateDto> blockedDates = new();
        private List<HolidayDto> holidays = new();
        private DateTime currentDate = DateTime.Today;
        
        // Professional Filter State
        private List<TeamMemberDto> professionals = new();
        private List<ProfessionalCommissionConfigDto> deskProfessionals = new();
        private string selectedProfessionalFilter = "";
        private bool isProfessionalUser = false;
        private string currentUserId = "";
        private string currentView = "week";
        private bool loading = false;
        private int startHour = 8;
        private int endHour = 19;

        // Dialog State
        private bool isAppointmentDialogOpen = false;
        private CreateAppointmentDto createModel = new();
        private UpdateAppointmentDto? updateModel;
        private bool isEditMode = false;
        private Guid _dialogKey = Guid.NewGuid();

        private bool isBlockDialogOpen = false;
        private BlockScheduleForm blockModel = new();

        private bool isPatientDialogOpen = false;
        private CreatePatientDto patientModel = new();
        private Guid? evolvingPatientId;

        private bool _paramsLoaded = false;

        protected override async Task OnInitializedAsync()
        {
            if (!string.IsNullOrEmpty(QueryView))
            {
                currentView = QueryView;
            }
            if (!string.IsNullOrEmpty(QueryDate) && DateTime.TryParse(QueryDate, out var parsedDate))
            {
                currentDate = parsedDate.Date;
            }

            await LoadCurrentUser();
            // TH2-08: Carregamento paralelo reduzindo tempo inicial da agenda
            await Task.WhenAll(
                LoadPatients(),
                LoadProfessionals(),
                LoadAppointments(),
                LoadHolidays()
            );
        }

        protected override async Task OnParametersSetAsync()
        {
            if (_paramsLoaded)
            {
                bool needsReload = false;
                if (!string.IsNullOrEmpty(QueryView) && currentView != QueryView)
                {
                    currentView = QueryView;
                    needsReload = true;
                }
                if (!string.IsNullOrEmpty(QueryDate) && DateTime.TryParse(QueryDate, out var parsedDate) && currentDate != parsedDate.Date)
                {
                    currentDate = parsedDate.Date;
                    needsReload = true;
                }

                if (needsReload)
                {
                    await LoadAppointments();
                }
            }

            if (QueryAction?.Equals("new", StringComparison.OrdinalIgnoreCase) == true && !isAppointmentDialogOpen)
            {
                await OpenCreateDialog();
            }

            _paramsLoaded = true;
        }

        private async Task LoadCurrentUser()
        {
            var authState = await AuthStateProvider.GetAuthenticationStateAsync();
            var user = authState.User;
            currentUserId = user.FindFirst(c => c.Type == ClaimTypes.NameIdentifier)?.Value ?? "";
            isProfessionalUser = user.IsInRole("Professional") && !user.IsInRole("Admin") && !user.IsInRole("Secretary");
        }

        private async Task LoadProfessionals()
        {
            try
            {
                var team = await AuthService.GetTeam();
                professionals = team.Where(m => m.Roles.Contains("Admin") || m.Roles.Contains("Professional")).ToList();
                var configs = await OperationsService.GetProfessionalsConfigAsync();
                deskProfessionals = configs
                    .Where(c => c.Role.Equals("Admin", StringComparison.OrdinalIgnoreCase) || c.Role.Equals("Professional", StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }
            catch (Exception) { /* Ignored */ }
        }

        // SPRINT P1: Filtro de 3 cliques nos chips de status da Agenda
        // 0 = Todos | 1 = Somente este status | 2 = Ocultar este status
        private AppointmentStatus? statusFilterTarget;
        private int statusFilterMode = 0;

        private void ToggleStatusFilter(AppointmentStatus status)
        {
            if (statusFilterTarget != status)
            {
                statusFilterTarget = status;
                statusFilterMode = 1;
            }
            else if (statusFilterMode == 1)
            {
                statusFilterMode = 2;
            }
            else
            {
                statusFilterTarget = null;
                statusFilterMode = 0;
            }

            ApplyStatusFilter();
        }

        private void ClearStatusFilter()
        {
            statusFilterTarget = null;
            statusFilterMode = 0;
            ApplyStatusFilter();
        }

        private void ApplyStatusFilter()
        {
            if (!statusFilterTarget.HasValue || statusFilterMode == 0)
            {
                appointments = _allAppointmentsCached;
            }
            else if (statusFilterMode == 1)
            {
                appointments = _allAppointmentsCached.Where(a => a.Status == statusFilterTarget.Value).ToList();
            }
            else
            {
                appointments = _allAppointmentsCached.Where(a => a.Status != statusFilterTarget.Value).ToList();
            }
        }

        private string GetStatusChipClass(AppointmentStatus status, string baseClasses)
        {
            if (statusFilterTarget != status || statusFilterMode == 0)
                return $"{baseClasses} cursor-pointer transition-all hover:brightness-95";

            if (statusFilterMode == 1)
                return $"{baseClasses} cursor-pointer transition-all ring-2 ring-blue-500 ring-offset-1 shadow-xs font-bold";

            return $"{baseClasses} cursor-pointer transition-all opacity-45 line-through";
        }

        private string GetStatusChipTitle(AppointmentStatus status, string label)
        {
            if (statusFilterTarget != status || statusFilterMode == 0)
                return $"1º clique: mostrar apenas '{label}'";
            if (statusFilterMode == 1)
                return $"Exibindo apenas '{label}'. Clique novamente para ocultar '{label}'.";
            return $"Ocultando '{label}'. Clique novamente para mostrar todos.";
        }

        private async Task FilterAppointments()
        {
            // Reload from backend to fetch correct Google Calendar events
            await LoadAppointments();
        }

        private async Task LoadHolidays()
        {
            try
            {
                holidays = await HolidayService.GetHolidaysAsync(currentDate.Year);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Erro ao carregar feriados: {ex.Message}");
            }
        }

        private async Task LoadPatients()
        {
            try
            {
                patients = await PatientService.GetAllAsync();
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Erro ao carregar {SettingsService.GetPatientLabel(true).ToLower()}: {ex.Message}", Severity.Error);
            }
        }

        private async Task LoadAppointments(bool showLoading = true)
        {
            if (showLoading)
            {
                loading = true;
                StateHasChanged();
            }
            try
            {
                var (start, end) = GetDateRange();
                string? filter = string.IsNullOrEmpty(selectedProfessionalFilter) ? null : selectedProfessionalFilter;

                _allAppointmentsCached = await AppointmentService.GetByDateRangeAsync(start, end, filter);
                ApplyStatusFilter();
                
                blockedDates = await ScheduleService.GetBlockedDatesAsync(start, end);
                
                UpdateCalendarHours();
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Erro ao carregar consultas: {ex.Message}", Severity.Error);
            }
            finally
            {
                if (showLoading)
                {
                    loading = false;
                    StateHasChanged();
                }
            }
        }

        private void UpdateCalendarHours()
        {
            int min = 8;
            int max = 19;

            if (appointments.Any())
            {
                var apptMin = appointments.Min(a => a.Start.Hour);
                var apptMax = appointments.Max(a => a.End.Hour > a.Start.Hour ? a.End.Hour : a.Start.Hour + 1);
                
                if (apptMin < min) min = apptMin;
                if (apptMax > max) max = apptMax;
            }

            if (blockedDates.Any())
            {
                var blockMin = blockedDates.Min(b => b.Start.Hour);
                var blockMax = blockedDates.Max(b => b.End.Hour > b.Start.Hour ? b.End.Hour : b.Start.Hour + 1);

                if (blockMin < min) min = blockMin;
                if (blockMax > max) max = blockMax;
            }

            startHour = Math.Max(0, min - 1);
            endHour = Math.Min(24, max + 1);
        }

        private (DateTime start, DateTime end) GetDateRange()
        {
            return currentView switch
            {
                "desk" or "day" => (currentDate.Date, currentDate.Date.AddDays(1)),
                "week" => GetWeekRange(currentDate),
                "month" => GetMonthRange(currentDate),
                _ => GetWeekRange(currentDate)
            };
        }

        private (DateTime start, DateTime end) GetWeekRange(DateTime date)
        {
            var diff = (7 + (date.DayOfWeek - DayOfWeek.Monday)) % 7;
            var monday = date.AddDays(-1 * diff).Date;
            return (monday, monday.AddDays(7));
        }

        private (DateTime start, DateTime end) GetMonthRange(DateTime date)
        {
            var firstDayOfMonth = new DateTime(date.Year, date.Month, 1);
            var lastDayOfMonth = firstDayOfMonth.AddMonths(1);
            return (firstDayOfMonth, lastDayOfMonth);
        }

        private string GetMonthYearText()
        {
            return currentView switch
            {
                "desk" or "day" => currentDate.ToString("dddd, dd 'de' MMMM 'de' yyyy", new System.Globalization.CultureInfo("pt-BR")),
                "month" => currentDate.ToString("MMMM 'de' yyyy", new System.Globalization.CultureInfo("pt-BR")),
                _ => currentDate.ToString("MMMM 'de' yyyy", new System.Globalization.CultureInfo("pt-BR"))
            };
        }

        private string GetMobileDateText()
        {
            return currentView switch
            {
                "desk" or "day" => currentDate.ToString("dd/MM/yyyy"),
                "week" => $"Semana {currentDate.ToString("dd/MM")}",
                "month" => currentDate.ToString("MMM/yyyy"),
                _ => currentDate.ToString("dd/MM/yyyy")
            };
        }

        private string GetWeekRangeText()
        {
            return currentView switch
            {
                "desk" or "day" => "",
                "week" => GetWeekRangeTextInternal(),
                "month" => "",
                _ => GetWeekRangeTextInternal()
            };
        }

        private string GetWeekRangeTextInternal()
        {
            var (start, end) = GetWeekRange(currentDate);
            return $"Semana de {start.Day} a {end.AddDays(-1).Day} de {start:MMMM}";
        }

        private async Task ChangeView(string view)
        {
            currentView = view;
            await LoadAppointments();
        }

        private async Task PreviousPeriod()
        {
            currentDate = currentView switch
            {
                "desk" or "day" => currentDate.AddDays(-1),
                "week" => currentDate.AddDays(-7),
                "month" => currentDate.AddMonths(-1),
                _ => currentDate.AddDays(-7)
            };
            await LoadAppointments();
        }

        private async Task NextPeriod()
        {
            currentDate = currentView switch
            {
                "desk" or "day" => currentDate.AddDays(1),
                "week" => currentDate.AddDays(7),
                "month" => currentDate.AddMonths(1),
                _ => currentDate.AddDays(7)
            };
            await LoadAppointments();
        }

        private async Task OpenCreateDialog()
        {
            await OpenCreateDialogForTime(currentDate.Date.AddHours(9));
        }

        private void OpenBlockDialog()
        {
            var start = DateTime.Now; 
            start = start.AddMinutes(-start.Minute).AddHours(1);
            blockModel = new BlockScheduleForm 
            { 
                Start = start, 
                End = start.AddHours(1) 
            };
            isBlockDialogOpen = true;
        }

        private async Task HandleBlockSave(BlockScheduleForm form)
        {
            try
            {
                if (!form.IsRecurrent)
                {
                    await ScheduleService.BlockDateAsync(form.ToDto());
                    Snackbar.Add("Período bloqueado com sucesso!", Severity.Success);
                }
                else
                {
                    var count = 0;
                    var current = form.Start.Date;
                    var endRecurrence = form.RecurrenceEnd!.Value.Date.AddDays(1).AddSeconds(-1);
                    var duration = form.End - form.Start;
                    var timeStart = form.Start.TimeOfDay;

                    while (current <= endRecurrence)
                    {
                        if (form.SelectedDays.Contains(current.DayOfWeek))
                        {
                            var blockStart = current.Add(timeStart);
                            var blockEnd = blockStart.Add(duration);
                            
                            var dto = new CreateBlockedDateDto
                            {
                                Start = blockStart,
                                End = blockEnd,
                                Description = form.Description
                            };

                            await ScheduleService.BlockDateAsync(dto);
                            count++;
                        }
                        current = current.AddDays(1);
                    }
                    Snackbar.Add($"{count} bloqueios criados com sucesso!", Severity.Success);
                }

                isBlockDialogOpen = false;
                await LoadAppointments();
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Erro ao bloquear data: {ex.Message}", Severity.Error);
            }
        }

        private async Task HandleBlockClick(BlockedDateDto block)
        {
            var confirmed = await JSRuntime.InvokeAsync<bool>("confirm", "Tem certeza que deseja remover este bloqueio?");
            if (confirmed)
            {
                try
                {
                    await ScheduleService.UnblockDateAsync(block.Id);
                    Snackbar.Add("Bloqueio removido com sucesso", Severity.Success);
                    await LoadAppointments();
                }
                catch (Exception ex)
                {
                    Snackbar.Add($"Erro ao remover bloqueio: {ex.Message}", Severity.Error);
                }
            }
        }

        private void CloseDialog()
        {
            isAppointmentDialogOpen = false;
        }

        private async Task HandleCreate(AppointmentForm form)
        {
            try
            {
                if (!form.IsRecurrent)
                {
                    await PreLoadPatientsIfNeeded();
                    await AppointmentService.CreateAsync(form.ToDto());
                    Snackbar.Add("Agendamento criado com sucesso!", Severity.Success);
                }
                else
                {
                    var count = 0;
                    var current = form.Start.Date;
                    var endRecurrence = form.RecurrenceEnd!.Value.Date.AddDays(1).AddSeconds(-1);
                    var duration = form.End - form.Start;
                    var timeStart = form.Start.TimeOfDay;
                    
                    // Generate a shared group ID for all appointments in this series
                    var recurrenceGroupId = Guid.NewGuid();

                    await PreLoadPatientsIfNeeded();

                    while (current <= endRecurrence)
                    {
                        if (form.SelectedDays.Contains(current.DayOfWeek))
                        {
                            var apptStart = current.Add(timeStart);
                            var apptEnd = apptStart.Add(duration);
                            
                            var dto = new CreateAppointmentDto
                            {
                                PatientId = form.PatientId,
                                Start = apptStart,
                                End = apptStart.Add(duration),
                                Notes = form.Notes,
                                ProfessionalId = form.ProfessionalId,
                                RecurrenceGroupId = recurrenceGroupId,
                                ServiceTypeId = form.ServiceTypeId,
                                ServicePrice = form.ServicePrice,
                                IsHomeCare = form.IsHomeCare,
                                HomeCareAddress = form.HomeCareAddress,
                                HomeCareDistanceKm = form.HomeCareDistanceKm,
                                HomeCareTravelCost = form.HomeCareTravelCost
                            };

                            await AppointmentService.CreateAsync(dto);
                            count++;
                        }
                        current = current.AddDays(1);
                    }
                    Snackbar.Add($"{count} agendamentos criados com sucesso!", Severity.Success);
                }

                CloseDialog();
                await LoadPatients();
                await LoadAppointments();
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Erro ao criar agendamento: {ex.Message}", Severity.Error);
            }
        }

        private async Task PreLoadPatientsIfNeeded()
        {
            if (patients == null || !patients.Any())
            {
                patients = await PatientService.GetAllAsync();
            }
        }

        private async Task HandleUpdate(UpdateAppointmentDto dto)
        {
            try
            {
                if (dto.Id == Guid.Empty)
                {
                    var createDto = new CreateAppointmentDto 
                    {
                        PatientId = dto.PatientId,
                        Start = dto.Start,
                        End = dto.End,
                        Notes = dto.Notes,
                        ExternalEventId = dto.ExternalEventId,
                        ProfessionalId = dto.ProfessionalId
                    };
                    await AppointmentService.CreateAsync(createDto);
                    Snackbar.Add("Agendamento importado com sucesso!", Severity.Success);
                }
                else
                {
                    await AppointmentService.UpdateAsync(dto);
                    Snackbar.Add("Agendamento atualizado com sucesso!", Severity.Success);
                }

                CloseDialog();
                await LoadAppointments();
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Erro ao atualizar agendamento: {ex.Message}", Severity.Error);
            }
        }

        private async Task HandleDelete(DeleteAppointmentArgs args)
        {
            try
            {
                await AppointmentService.DeleteAsync(args.Id, args.Scope);
                Snackbar.Add(args.Scope == "ALL" ? "Série excluída com sucesso!" : "Agendamento excluído com sucesso!", Severity.Success);
                CloseDialog();
                await LoadAppointments();
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Erro ao excluir agendamento: {ex.Message}", Severity.Error);
            }
        }        private AppointmentDto? _clipboardAppointment;

        private void CopyAppointment(AppointmentDto appt)
        {
            _clipboardAppointment = appt;
            Snackbar.Add(
                $"Consulta de {appt.PatientName} copiada! Toque em um horário vago para colar.",
                Severity.Info,
                actionText: "Cancelar",
                onAction: () => { ClearClipboard(); return Task.CompletedTask; },
                durationMs: 8000
            );
            StateHasChanged();
        }

        private void ClearClipboard()
        {
            _clipboardAppointment = null;
            StateHasChanged();
        }

        private string GetDurationText(AppointmentDto appt)
        {
            var diff = appt.End - appt.Start;
            if (diff.TotalHours >= 1 && diff.Minutes == 0)
                return $"{(int)diff.TotalHours}h";
            if (diff.TotalHours >= 1)
                return $"{(int)diff.TotalHours}h {diff.Minutes}m";
            return $"{diff.Minutes}min";
        }

        private async Task PasteAppointmentAsync(DateTime targetTime, string? targetProfessionalId = null)
        {
            if (_clipboardAppointment == null) return;

            var cleanTargetTime = DateTime.SpecifyKind(targetTime, DateTimeKind.Unspecified);
            var duration = _clipboardAppointment.End - _clipboardAppointment.Start;
            var newEnd = DateTime.SpecifyKind(cleanTargetTime.Add(duration), DateTimeKind.Unspecified);

            var createDto = new CreateAppointmentDto
            {
                PatientId = _clipboardAppointment.PatientId,
                ProfessionalId = targetProfessionalId ?? _clipboardAppointment.ProfessionalId,
                Start = cleanTargetTime,
                End = newEnd,
                Notes = _clipboardAppointment.Notes
            };

            var patientName = _clipboardAppointment.PatientName;
            _clipboardAppointment = null;
            StateHasChanged();

            try
            {
                var created = await AppointmentService.CreateAsync(createDto);
                
                Snackbar.Add(
                    $"Consulta de {patientName} colada para {targetTime:dd/MM HH:mm}!",
                    Severity.Success,
                    actionText: "Desfazer",
                    onAction: async () => await DeletePastedAppointmentAsync(created.Id),
                    durationMs: 7000
                );

                await LoadAppointments(showLoading: false);
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Erro ao colar consulta: {ex.Message}", Severity.Error);
            }
        }

        private async Task DeletePastedAppointmentAsync(Guid appointmentId)
        {
            try
            {
                await AppointmentService.DeleteAsync(appointmentId, null);
                Snackbar.Add("Cópia da consulta desfeita com sucesso!", Severity.Info);
                await LoadAppointments(showLoading: false);
                await InvokeAsync(StateHasChanged);
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Erro ao desfazer cópia: {ex.Message}", Severity.Error);
            }
        }

        private async Task HandleSlotClick(DateTime dateTime)
        {
            if (_clipboardAppointment != null)
            {
                await PasteAppointmentAsync(dateTime);
            }
            else
            {
                await OpenCreateDialogForTime(dateTime);
            }
        }

        private async Task HandleDateClick(DateTime date)
        {
            currentDate = date;
            await ChangeView("day");
        }

        private async Task HandleDeskSlotClick((DateTime SlotTime, string? ProfessionalId) args)
        {
            if (_clipboardAppointment != null)
            {
                await PasteAppointmentAsync(args.SlotTime, args.ProfessionalId);
            }
            else
            {
                createModel = new CreateAppointmentDto
                {
                    Start = args.SlotTime,
                    End = args.SlotTime.AddHours(1),
                    ProfessionalId = args.ProfessionalId
                };
                updateModel = null;
                isEditMode = false;
                isAppointmentDialogOpen = true;
                _dialogKey = Guid.NewGuid();
            }
        }

        private Task OpenCreateDialogForTime(DateTime startTime)
        {
            createModel = new CreateAppointmentDto { Start = startTime, End = startTime.AddHours(1) };
            updateModel = null;
            isEditMode = false;
            isAppointmentDialogOpen = true;
            _dialogKey = Guid.NewGuid();
            return Task.CompletedTask;
        }

        private Task OpenEditDialog(AppointmentDto appointment)
        {
            updateModel = new UpdateAppointmentDto
            {
                Id = appointment.Id,
                PatientId = appointment.PatientId,
                ProfessionalId = appointment.ProfessionalId,
                Start = appointment.Start,
                End = appointment.End,
                Status = appointment.Status,
                Notes = appointment.Notes,
                ExternalEventId = appointment.ExternalEventId,
                PatientName = appointment.PatientName,
                RecurrenceGroupId = appointment.RecurrenceGroupId,
                UsedSessions = appointment.UsedSessions,
                TotalSessions = appointment.TotalSessions,
                RescheduleReason = appointment.RescheduleReason,
                RescheduledCount = appointment.RescheduledCount,
                OriginalStart = appointment.OriginalStart,
                RescheduledAt = appointment.RescheduledAt,
                ServiceTypeId = appointment.ServiceTypeId,
                ServiceTypeName = appointment.ServiceTypeName,
                ServiceTypeColor = appointment.ServiceTypeColor,
                ServicePrice = appointment.ServicePrice,
                IsHomeCare = appointment.IsHomeCare,
                HomeCareAddress = appointment.HomeCareAddress,
                HomeCareDistanceKm = appointment.HomeCareDistanceKm,
                HomeCareTravelCost = appointment.HomeCareTravelCost,
                CommissionAmount = appointment.CommissionAmount
            };
            
            createModel = new CreateAppointmentDto 
            { 
                PatientId = appointment.PatientId,
                ProfessionalId = appointment.ProfessionalId,
                Start = appointment.Start, 
                End = appointment.End,
                Notes = appointment.Notes
            };
            
            isEditMode = true;
            isAppointmentDialogOpen = true;
            _dialogKey = Guid.NewGuid();
            return Task.CompletedTask;
        }

        private Task HandleEvolve(Guid patientId)
        {
            evolvingPatientId = patientId;
            var p = patients.FirstOrDefault(x => x.Id == patientId);
            if (p != null)
            {
                patientModel = new CreatePatientDto 
                { 
                    FullName = p.FullName, 
                    Email = p.Email,
                    Phone = p.Phone,
                    CPF = p.CPF,
                    BirthDate = p.BirthDate,
                    Address = p.Address
                };
            }
            else 
            { 
                patientModel = new CreatePatientDto(); 
            }

            isAppointmentDialogOpen = false;
            isPatientDialogOpen = true;
            return Task.CompletedTask;
        }

        private async Task HandlePatientSave(CreatePatientDto dto)
        {
            if (evolvingPatientId.HasValue)
            {
                try 
                {
                   var updateDto = new UpdatePatientDto
                   {
                       Id = evolvingPatientId.Value,
                       FullName = dto.FullName,
                       Email = dto.Email,
                       Phone = dto.Phone,
                       CPF = dto.CPF,
                       BirthDate = dto.BirthDate,
                       Address = dto.Address,
                       Active = true
                   };
                   await PatientService.UpdateAsync(evolvingPatientId.Value, updateDto);
                   Snackbar.Add($"Dados do {SettingsService.GetPatientLabel().ToLower()} atualizados.", Severity.Success);
                   await LoadPatients();
                }
                catch(Exception ex)
                {
                    Snackbar.Add($"Erro ao atualizar {SettingsService.GetPatientLabel().ToLower()}: " + ex.Message, Severity.Error);
                }
            }

            isPatientDialogOpen = false;
        }

        private class AppointmentUndoState
        {
            public Guid AppointmentId { get; set; }
            public DateTime PreviousStart { get; set; }
            public DateTime PreviousEnd { get; set; }
            public DateTime NewStart { get; set; }
            public DateTime NewEnd { get; set; }
            public AppointmentDto Appointment { get; set; } = null!;
            public int PreviousRescheduledCount { get; set; }
            public DateTime? PreviousOriginalStart { get; set; }
            public DateTime? PreviousRescheduledAt { get; set; }
            public string? PreviousRescheduleReason { get; set; }
        }

        private AppointmentUndoState? _lastMovedAppointmentUndo;

        private async Task HandleKeyDown(Microsoft.AspNetCore.Components.Web.KeyboardEventArgs e)
        {
            if (e.Key == "Escape" && _clipboardAppointment != null)
            {
                ClearClipboard();
                Snackbar.Add("Cópia cancelada.", Severity.Normal);
            }
            else if (e.CtrlKey && (e.Key == "z" || e.Key == "Z") && _lastMovedAppointmentUndo != null)
            {
                await UndoLastAppointmentMoveAsync();
            }
        }

        private async Task UndoLastAppointmentMoveAsync()
        {
            if (_lastMovedAppointmentUndo == null) return;

            var undo = _lastMovedAppointmentUndo;
            _lastMovedAppointmentUndo = null;

            try
            {
                // 1. Reversão otimista local (tanto na lista ativa quanto na referência capturada)
                var currentAppt = appointments.FirstOrDefault(a => a.Id == undo.AppointmentId) ?? undo.Appointment;
                currentAppt.Start = undo.PreviousStart;
                currentAppt.End = undo.PreviousEnd;
                currentAppt.RescheduledCount = undo.PreviousRescheduledCount;
                currentAppt.OriginalStart = undo.PreviousOriginalStart;
                currentAppt.RescheduledAt = undo.PreviousRescheduledAt;
                currentAppt.RescheduleReason = undo.PreviousRescheduleReason;

                undo.Appointment.Start = undo.PreviousStart;
                undo.Appointment.End = undo.PreviousEnd;
                undo.Appointment.RescheduledCount = undo.PreviousRescheduledCount;
                undo.Appointment.OriginalStart = undo.PreviousOriginalStart;
                undo.Appointment.RescheduledAt = undo.PreviousRescheduledAt;
                undo.Appointment.RescheduleReason = undo.PreviousRescheduleReason;
                await InvokeAsync(StateHasChanged);

                var updateDto = new UpdateAppointmentDto
                {
                    Id = undo.Appointment.Id,
                    PatientId = undo.Appointment.PatientId,
                    ProfessionalId = undo.Appointment.ProfessionalId,
                    Start = undo.PreviousStart,
                    End = undo.PreviousEnd,
                    Status = undo.Appointment.Status,
                    Notes = undo.Appointment.Notes,
                    ExternalEventId = undo.Appointment.ExternalEventId,
                    PatientName = undo.Appointment.PatientName,
                    RecurrenceGroupId = undo.Appointment.RecurrenceGroupId,
                    EditScope = undo.Appointment.RecurrenceGroupId.HasValue ? "THIS" : null,
                    RescheduledCount = undo.PreviousRescheduledCount,
                    OriginalStart = undo.PreviousOriginalStart,
                    RescheduledAt = undo.PreviousRescheduledAt,
                    RescheduleReason = undo.PreviousRescheduleReason,
                    IsInternalAdjustment = true
                };

                // 2. Persistir reversão no backend silenciosamente
                await AppointmentService.UpdateAsync(updateDto);
                Snackbar.Add("Reagendamento desfeito com sucesso!", Severity.Info);

                // 3. Recarregar em background
                await LoadAppointments(showLoading: false);
                await InvokeAsync(StateHasChanged);
            }
            catch (Exception ex)
            {
                Snackbar.Add($"Erro ao desfazer reagendamento: {ex.Message}", Severity.Error);
                await LoadAppointments();
            }
        }

        private async Task HandleAppointmentMoved(AppointmentMovedArgs args)
        {
            var originalStart = args.Appointment.Start;
            var originalEnd = args.Appointment.End;
            var prevCount = args.Appointment.RescheduledCount;
            var prevOriginalStart = args.Appointment.OriginalStart;
            var prevRescheduledAt = args.Appointment.RescheduledAt;
            var prevReason = args.Appointment.RescheduleReason;

            try
            {
                var newStart = DateTime.SpecifyKind(args.NewStart, DateTimeKind.Unspecified);
                var newEnd = DateTime.SpecifyKind(args.NewEnd, DateTimeKind.Unspecified);

                // 1. Atualização Otimista local
                args.Appointment.Start = newStart;
                args.Appointment.End = newEnd;
                StateHasChanged();

                // 2. Registrar estado para Desfazer (Undo) com metadados originais de remarcação ANTES do update
                _lastMovedAppointmentUndo = new AppointmentUndoState
                {
                    AppointmentId = args.Appointment.Id,
                    PreviousStart = originalStart,
                    PreviousEnd = originalEnd,
                    NewStart = newStart,
                    NewEnd = newEnd,
                    Appointment = args.Appointment,
                    PreviousRescheduledCount = prevCount,
                    PreviousOriginalStart = prevOriginalStart,
                    PreviousRescheduledAt = prevRescheduledAt,
                    PreviousRescheduleReason = prevReason
                };

                var updateDto = new UpdateAppointmentDto
                {
                    Id = args.Appointment.Id,
                    PatientId = args.Appointment.PatientId,
                    ProfessionalId = args.Appointment.ProfessionalId,
                    Start = newStart,
                    End = newEnd,
                    Status = args.Appointment.Status,
                    Notes = args.Appointment.Notes,
                    ExternalEventId = args.Appointment.ExternalEventId,
                    PatientName = args.Appointment.PatientName,
                    RecurrenceGroupId = args.Appointment.RecurrenceGroupId,
                    EditScope = args.Appointment.RecurrenceGroupId.HasValue ? "THIS" : null,
                    RescheduleReason = args.Appointment.RescheduleReason
                };

                // 3. Persistir no backend silenciosamente
                await AppointmentService.UpdateAsync(updateDto);

                // 4. Notificar com botão de ação Desfazer
                Snackbar.Add(
                    $"Consulta movida para {newStart:dd/MM HH:mm}.",
                    Severity.Success,
                    actionText: "Desfazer",
                    onAction: UndoLastAppointmentMoveAsync,
                    durationMs: 7000
                );
                
                // 5. Recarregar em background silenciosamente
                await LoadAppointments(showLoading: false);
            }
            catch (Exception ex)
            {
                // 6. Reverter se falhar
                args.Appointment.Start = originalStart;
                args.Appointment.End = originalEnd;
                StateHasChanged();

                Snackbar.Add($"Erro ao reagendar: {ex.Message}", Severity.Error);
            }
        }

        protected override async Task OnAfterRenderAsync(bool firstRender)
        {
            if (firstRender)
            {
                try
                {
                    _dotNetRef = DotNetObjectReference.Create(this);
                    await JSRuntime.InvokeVoidAsync("PetFlowTouchDrag.init", _dotNetRef);
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Erro ao inicializar Touch Drag: {ex.Message}");
                }
            }
        }

        [JSInvokable]
        public async Task MoveAppointmentFromTouchAsync(string appointmentIdStr, string targetSlotTimeIso)
        {
            if (Guid.TryParse(appointmentIdStr, out var apptId) && 
                DateTime.TryParse(targetSlotTimeIso, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var rawTime))
            {
                var targetTime = DateTime.SpecifyKind(rawTime, DateTimeKind.Unspecified);
                var appt = appointments.FirstOrDefault(a => a.Id == apptId);
                if (appt != null && appt.Start != targetTime)
                {
                    var duration = appt.End - appt.Start;
                    var newEnd = DateTime.SpecifyKind(targetTime.Add(duration), DateTimeKind.Unspecified);
                    await HandleAppointmentMoved(new AppointmentMovedArgs
                    {
                        Appointment = appt,
                        NewStart = targetTime,
                        NewEnd = newEnd
                    });
                }
            }
        }

        public void Dispose()
        {
            _dotNetRef?.Dispose();
        }
    }
}
