using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Domain.Enums;
using PetFlow.Shared.DTOs.Appointments;
using PetFlow.Shared.DTOs.Integrations;

namespace PetFlow.Infrastructure.Services
{
    public class AppointmentService : IAppointmentService
    {
        private readonly IPetFlowDbContext _context;
        private readonly IGoogleCalendarService _calendarService;
        private readonly ICurrentUserService _currentUserService;
        private readonly ILogger<AppointmentService> _logger;

        private readonly IAuditLogService _auditLogService;

        public AppointmentService(
            IPetFlowDbContext context,
            IGoogleCalendarService calendarService,
            ICurrentUserService currentUserService,
            ILogger<AppointmentService> logger,
            IAuditLogService auditLogService)
        {
            _context = context;
            _calendarService = calendarService;
            _currentUserService = currentUserService;
            _logger = logger;
            _auditLogService = auditLogService;
        }

        private async Task<string> GetEventTitlePrefixAsync(string userId, CancellationToken ct)
        {
            var tenantId = _currentUserService.TenantId;
            var tenant = await _context.Tenants.FindAsync(new object[] { tenantId }, ct);
                
            var type = tenant?.BusinessType ?? BusinessType.Health;
            
            return type switch
            {
                BusinessType.Health => "Agendamento",
                BusinessType.Beauty => "Sessão",
                BusinessType.Art => "Sessão",
                BusinessType.Services => "Atendimento",
                _ => "Agendamento"
            };
        }

        private async Task<string> GetEventDescriptionPrefixAsync(string userId, string action, CancellationToken ct)
        {
            var tenantId = _currentUserService.TenantId;
            var tenant = await _context.Tenants.FindAsync(new object[] { tenantId }, ct);
            var type = tenant?.BusinessType ?? BusinessType.Health;
            
            var label = type switch
            {
                BusinessType.Health => "Consulta",
                BusinessType.Beauty => "Sessão",
                BusinessType.Art => "Sessão",
                BusinessType.Services => "Atendimento",
                _ => "Agendamento"
            };

            return $"{label} {action} via PetFlow";
        }

        public async Task<AppointmentDto> CreateAsync(CreateAppointmentDto dto, CancellationToken ct = default)
        {
            var cleanStart = DateTime.SpecifyKind(dto.Start, DateTimeKind.Unspecified);
            var cleanEnd = DateTime.SpecifyKind(dto.End, DateTimeKind.Unspecified);

            ServiceType? serviceType = null;
            if (dto.ServiceTypeId.HasValue)
            {
                serviceType = await _context.ServiceTypes.FirstOrDefaultAsync(st => st.Id == dto.ServiceTypeId.Value, ct);
            }

            var isHomeCare = dto.IsHomeCare || (serviceType?.IsHomeCareDefault == true);
            var servicePrice = dto.ServicePrice ?? serviceType?.DefaultPrice;

            var appointment = new Appointment
            {
                Id = Guid.NewGuid(),
                PatientId = dto.PatientId,
                ProfessionalId = dto.ProfessionalId,
                Start = cleanStart,
                End = cleanEnd,
                Status = AppointmentStatus.Scheduled,
                Notes = dto.Notes,
                CreatedAt = DateTime.UtcNow,
                ExternalEventId = dto.ExternalEventId,
                RecurrenceGroupId = dto.RecurrenceGroupId,
                IsHomeCare = isHomeCare,
                HomeCareAddress = dto.HomeCareAddress,
                HomeCareDistanceKm = dto.HomeCareDistanceKm,
                HomeCareTravelCost = dto.HomeCareTravelCost,
                ServiceTypeId = dto.ServiceTypeId,
                ServicePrice = servicePrice
            };

            _context.Appointments.Add(appointment);
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Create", "Appointment", appointment.Id.ToString(), $"Agendamento criado para o paciente {dto.PatientId}.", null, appointment);

            // Sync with Google Calendar ONLY if it doesn't have an ExternalEventId yet
            if (string.IsNullOrEmpty(dto.ExternalEventId))
            {
                try
                {
                    // Use ProfessionalId if available, otherwise fallback to current user
                    var userId = !string.IsNullOrEmpty(dto.ProfessionalId) ? dto.ProfessionalId : _currentUserService.UserId;
                    
                    if (!string.IsNullOrEmpty(userId))
                    {
                        var patient = await _context.Patients.FindAsync(new object[] { dto.PatientId }, ct);
                        var prefix = await GetEventTitlePrefixAsync(userId, ct);
                        var title = $"{prefix}: {patient?.FullName ?? "Agendamento"}";
                        var description = dto.Notes ?? await GetEventDescriptionPrefixAsync(userId, "criado", ct);

                        var googleEventId = await _calendarService.CreateEventAsync(userId, title, description, appointment.Start, appointment.End);
                        
                        // Explicitly check for null (Integration missing)
                        if (string.IsNullOrEmpty(googleEventId))
                        {
                             _logger.LogWarning("Google Sync returned null ID. Likely no integration found for User {UserId}", userId);
                        }
                        else 
                        {
                            appointment.ExternalEventId = googleEventId;
                            await _context.SaveChangesAsync(ct);
                            _logger.LogInformation("Appointment {AppointmentId} synced to Google Calendar: {EventId}", appointment.Id, googleEventId);
                        }
                    }
                }
                catch (InvalidOperationException ex) when (ex.Message.Contains("Google Calendar"))
                { 
                    // User-friendly Google Calendar errors (token expired, not connected, etc.)
                    _logger.LogWarning(ex, "Google Calendar sync failed for appointment {AppointmentId}: {Message}", appointment.Id, ex.Message);
                    // Don't throw - appointment was already saved successfully
                }
                catch (Exception ex) 
                { 
                    _logger.LogError(ex, "Unexpected error syncing appointment {AppointmentId} with Google Calendar", appointment.Id);
                    // Don't throw - appointment was already saved successfully
                }
            }

            return await GetByIdAsync(appointment.Id, ct) ?? throw new Exception("Failed to create");
        }

        public async Task<AppointmentDto> UpdateAsync(UpdateAppointmentDto dto, CancellationToken ct = default)
        {
            var appointment = await _context.Appointments.FindAsync(new object[] { dto.Id }, ct);
            if (appointment == null) throw new Exception("Appointment not found");

            // Handle recurring appointment edits
            if (appointment.RecurrenceGroupId.HasValue && !string.IsNullOrEmpty(dto.EditScope))
            {
                if (dto.EditScope == "ALL")
                {
                    // Edit all appointments in the series
                    return await UpdateRecurringSeriesAsync(appointment, dto, ct);
                }
                else if (dto.EditScope == "THIS")
                {
                    // Edit only this instance - remove from recurrence group
                    appointment.RecurrenceGroupId = null;
                    _logger.LogInformation("Appointment {Id} removed from recurrence group", appointment.Id);
                }
            }

            var cleanStart = DateTime.SpecifyKind(dto.Start, DateTimeKind.Unspecified);
            var cleanEnd = DateTime.SpecifyKind(dto.End, DateTimeKind.Unspecified);

            // Reschedule tracking
            if (appointment.Start != cleanStart)
            {
                if (!dto.IsInternalAdjustment)
                {
                    if (appointment.OriginalStart == null)
                    {
                        appointment.OriginalStart = appointment.Start;
                    }
                    appointment.RescheduledCount++;
                    appointment.RescheduledAt = DateTime.UtcNow;
                }
                else
                {
                    // Internal adjustment or Undo restoration
                    appointment.RescheduledCount = dto.RescheduledCount;
                    appointment.OriginalStart = dto.OriginalStart;
                    appointment.RescheduledAt = dto.RescheduledAt;
                    if (appointment.RescheduledCount == 0)
                    {
                        appointment.OriginalStart = null;
                        appointment.RescheduledAt = null;
                    }
                }
            }
            else if (dto.IsInternalAdjustment)
            {
                // Manual correction/decrement without date change
                appointment.RescheduledCount = dto.RescheduledCount;
                appointment.OriginalStart = dto.OriginalStart;
                appointment.RescheduledAt = dto.RescheduledAt;
                if (appointment.RescheduledCount == 0)
                {
                    appointment.OriginalStart = null;
                    appointment.RescheduledAt = null;
                }
            }

            appointment.RescheduleReason = dto.RescheduleReason;

            var oldProfessionalId = appointment.ProfessionalId;
            var isProfessionalChanged = oldProfessionalId != dto.ProfessionalId;

            var oldStatus = appointment.Status;
            appointment.PatientId = dto.PatientId;
            appointment.ProfessionalId = dto.ProfessionalId;
            appointment.Start = cleanStart;
            appointment.End = cleanEnd;
            appointment.Status = dto.Status;
            appointment.Notes = dto.Notes;
            appointment.ExternalEventId = dto.ExternalEventId;
            appointment.IsHomeCare = dto.IsHomeCare;
            appointment.HomeCareAddress = dto.HomeCareAddress;
            appointment.HomeCareDistanceKm = dto.HomeCareDistanceKm;
            appointment.HomeCareTravelCost = dto.HomeCareTravelCost;
            appointment.ServiceTypeId = dto.ServiceTypeId;
            if (dto.ServicePrice.HasValue)
            {
                appointment.ServicePrice = dto.ServicePrice;
            }
            else if (dto.ServiceTypeId.HasValue && !appointment.ServicePrice.HasValue)
            {
                var st = await _context.ServiceTypes.FirstOrDefaultAsync(x => x.Id == dto.ServiceTypeId.Value, ct);
                appointment.ServicePrice = st?.DefaultPrice;
            }

            // FIN-08: Calcula e congela comissão ao concluir atendimento
            if (appointment.Status == AppointmentStatus.Completed)
            {
                appointment.CommissionAmount = await ComputeCommissionAsync(appointment, ct);
            }
            else if (oldStatus == AppointmentStatus.Completed && appointment.Status != AppointmentStatus.Completed)
            {
                appointment.CommissionAmount = null;
            }

            // Session control: Completed or Absent consumes a session!
            if (!IsSessionConsumingStatus(oldStatus) && IsSessionConsumingStatus(appointment.Status))
            {
                var patientPlan = await FindApplicablePatientPlanAsync(appointment.PatientId, appointment.Start, ct);
                if (patientPlan != null)
                {
                    patientPlan.UsedSessions++;
                }
            }
            else if (IsSessionConsumingStatus(oldStatus) && !IsSessionConsumingStatus(appointment.Status))
            {
                var patientPlan = await FindApplicablePatientPlanAsync(appointment.PatientId, appointment.Start, ct);
                if (patientPlan != null && patientPlan.UsedSessions > 0)
                {
                    patientPlan.UsedSessions--;
                }
            }

            var oldValues = new { appointment.Status, appointment.Start, appointment.End, appointment.ProfessionalId };
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Update", "Appointment", appointment.Id.ToString(), $"Agendamento {appointment.Id} atualizado.", oldValues, appointment);

            // Sync with Google Calendar
            if (!string.IsNullOrEmpty(appointment.ExternalEventId))
            {
                // Usage of ProfessionalId logic: 
                // If we are switching professionals, we need to DELETE from OLD and CREATE in NEW
                if (isProfessionalChanged)
                {
                    // 1. Delete from Old Professional
                    try
                    {
                        var oldUserId = !string.IsNullOrEmpty(oldProfessionalId) ? oldProfessionalId : _currentUserService.UserId;
                        if (!string.IsNullOrEmpty(oldUserId))
                        {
                            await _calendarService.DeleteEventAsync(oldUserId, appointment.ExternalEventId);
                        }
                    }
                    catch (Exception ex) { _logger.LogError(ex, "Error deleting event from old pro calendar"); }

                    // 2. Create in New Professional
                    try
                    {
                        var newUserId = !string.IsNullOrEmpty(appointment.ProfessionalId) ? appointment.ProfessionalId : _currentUserService.UserId;
                        if (!string.IsNullOrEmpty(newUserId))
                        {
                            var patient = await _context.Patients.FindAsync(new object[] { appointment.PatientId }, ct);
                            var prefix = await GetEventTitlePrefixAsync(newUserId, ct);
                            var title = $"{prefix}: {patient?.FullName ?? "Agendamento"}";
                            var description = appointment.Notes ?? await GetEventDescriptionPrefixAsync(newUserId, "reagendado", ct);

                            var googleEventId = await _calendarService.CreateEventAsync(newUserId, title, description, appointment.Start, appointment.End);
                            
                            if (!string.IsNullOrEmpty(googleEventId))
                            {
                                appointment.ExternalEventId = googleEventId;
                                await _context.SaveChangesAsync(ct);
                            }
                            else
                            {
                                // If creation failed (e.g. no calendar connected), clear the ID since we deleted the old one
                                appointment.ExternalEventId = null;
                                await _context.SaveChangesAsync(ct);
                            }
                        }
                    }
                    catch (Exception ex) { _logger.LogError(ex, "Error creating event in new pro calendar"); }
                }
                else
                {
                    // Update existing event on same professional
                    try
                    {
                        var userId = !string.IsNullOrEmpty(appointment.ProfessionalId) ? appointment.ProfessionalId : _currentUserService.UserId;
                        
                        if (!string.IsNullOrEmpty(userId))
                        {
                            var patient = await _context.Patients.FindAsync(new object[] { appointment.PatientId }, ct);
                            var prefix = await GetEventTitlePrefixAsync(userId, ct);
                            var title = $"{prefix}: {patient?.FullName ?? "Agendamento"}";
                            var description = appointment.Notes ?? await GetEventDescriptionPrefixAsync(userId, "atualizado", ct);

                            try
                            {
                                await _calendarService.UpdateEventAsync(userId, appointment.ExternalEventId, title, description, appointment.Start, appointment.End);
                            }
                            catch (Google.GoogleApiException ex) when (ex.Error.Code == 404 || ex.Error.Code == 410)
                            {
                                // Event not found in current calendar (maybe calendar changed or event deleted manually).
                                // Try to recreate it.
                                _logger.LogWarning("Event {EventId} not found during update (404). Recreating in current calendar.", appointment.ExternalEventId);
                                var newEventId = await _calendarService.CreateEventAsync(userId, title, description, appointment.Start, appointment.End);
                                if (!string.IsNullOrEmpty(newEventId))
                                {
                                    appointment.ExternalEventId = newEventId;
                                    await _context.SaveChangesAsync(ct);
                                }
                            }
                        }
                    }
                    catch (Exception ex) { _logger.LogError(ex, "Error updating Google event"); }
                }
            }

            return await GetByIdAsync(appointment.Id, ct) ?? throw new Exception("Failed to update");
        }

        public async Task<bool> DeleteAsync(Guid id, string? deleteScope = null, CancellationToken ct = default)
        {
            var appointment = await _context.Appointments.FindAsync(new object[] { id }, ct);
            if (appointment == null) return false;

            // Handle recurring appointment deletion
            if (appointment.RecurrenceGroupId.HasValue && !string.IsNullOrEmpty(deleteScope))
            {
                if (deleteScope == "ALL")
                {
                    // Delete all appointments in the series
                    return await DeleteRecurringSeriesAsync(appointment, ct);
                }
                // If "THIS", just delete this one (falls through to normal delete)
            }

            // Delete single appointment
            _context.Appointments.Remove(appointment);
            
            if (!string.IsNullOrEmpty(appointment.ExternalEventId))
            {
                try
                {
                    // Use ProfessionalId if available, otherwise fallback to current user
                    var userId = !string.IsNullOrEmpty(appointment.ProfessionalId) ? appointment.ProfessionalId : _currentUserService.UserId;

                    if (!string.IsNullOrEmpty(userId))
                    {
                        await _calendarService.DeleteEventAsync(userId, appointment.ExternalEventId);
                    }
                }
                catch (Exception) { /* Log error */ }
            }

            var description = $"Agendamento {id} excluído.";
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Delete", "Appointment", id.ToString(), description, appointment, null);
            return true;
        }

        private async Task<bool> DeleteRecurringSeriesAsync(Appointment masterAppointment, CancellationToken ct)
        {
            _logger.LogInformation("Deleting all appointments in recurrence group {GroupId}", masterAppointment.RecurrenceGroupId);
            
            // Get all appointments in the series
            var seriesAppointments = await _context.Appointments
                .Where(a => a.RecurrenceGroupId == masterAppointment.RecurrenceGroupId)
                .ToListAsync(ct);
            
            _logger.LogInformation("Found {Count} appointments to delete", seriesAppointments.Count);
            
            // Delete from Google Calendar first
            foreach (var appt in seriesAppointments)
            {
                if (!string.IsNullOrEmpty(appt.ExternalEventId))
                {
                    try
                    {
                        var userId = !string.IsNullOrEmpty(appt.ProfessionalId) ? appt.ProfessionalId : _currentUserService.UserId;
                        
                        if (!string.IsNullOrEmpty(userId))
                        {
                            await _calendarService.DeleteEventAsync(userId, appt.ExternalEventId);
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Error deleting event {EventId} from Google Calendar", appt.ExternalEventId);
                    }
                }
            }
            
            // Delete from database
            _context.Appointments.RemoveRange(seriesAppointments);
            await _context.SaveChangesAsync(ct);
            
            return true;
        }

        public async Task<List<AppointmentDto>> GetAllAsync(CancellationToken ct = default)
        {
            var query = from a in _context.Appointments.Include(p => p.Patient).Include(a => a.ServiceType)
                        join u in _context.Users on a.ProfessionalId equals u.Id into users
                        from u in users.DefaultIfEmpty()
                        select new { Appointment = a, ProfName = u.FullName };
                        
            var result = await query.ToListAsync(ct);
            
            return result.Select(x => {
                var dto = MapToDto(x.Appointment);
                dto.ProfessionalName = x.ProfName;
                return dto;
            }).ToList();
        }

        public async Task<AppointmentDto?> GetByIdAsync(Guid id, CancellationToken ct = default)
        {
            var query = from a in _context.Appointments.Include(p => p.Patient).Include(a => a.ServiceType).Where(x => x.Id == id)
                        join u in _context.Users on a.ProfessionalId equals u.Id into users
                        from u in users.DefaultIfEmpty()
                        select new { Appointment = a, ProfName = u.FullName };
            
            var result = await query.FirstOrDefaultAsync(ct);
            
            if (result != null)
            {
                var dto = MapToDto(result.Appointment);
                dto.ProfessionalName = result.ProfName;

                // Load session info explicitly if not included
                var plan = await _context.PatientPlans
                    .Where(pp => pp.PatientId == dto.PatientId && pp.Active)
                    .OrderByDescending(pp => pp.StartDate)
                    .FirstOrDefaultAsync(ct);
                
                if (plan != null)
                {
                    dto.UsedSessions = plan.UsedSessions;
                    dto.TotalSessions = plan.TotalSessions;
                }

                return dto;
            }
            return null;
        }

        public async Task<List<AppointmentDto>> GetByDateRangeAsync(DateTime start, DateTime end, string? professionalId = null, CancellationToken ct = default)
        {
            IQueryable<Appointment> baseQuery = _context.Appointments
                .Include(p => p.Patient)
                .Include(a => a.ServiceType)
                .Where(a => a.Start >= start && a.Start <= end);

            if (!string.IsNullOrEmpty(professionalId))
            {
                baseQuery = baseQuery.Where(a => a.ProfessionalId == professionalId);
            }

            var query = from a in baseQuery
                        join u in _context.Users on a.ProfessionalId equals u.Id into users
                        from u in users.DefaultIfEmpty()
                        orderby a.Start
                        select new { Appointment = a, ProfName = u.FullName };

            var result = await query.ToListAsync(ct);

            var dtos = result.Select(x => {
                var dto = MapToDto(x.Appointment);
                dto.ProfessionalName = x.ProfName;
                return dto;
            }).ToList();

            // Fetch Google Calendar Events
            try
            {
                var usersToSync = new List<(string Id, string Name)>();

                if (!string.IsNullOrEmpty(professionalId))
                {
                    var user = await _context.Users
                        .Where(u => u.Id == professionalId)
                        .Select(u => new { u.Id, u.FullName })
                        .FirstOrDefaultAsync(ct);
                        
                    if (user != null) usersToSync.Add((user.Id, user.FullName));
                }
                else
                {
                    var tenantId = _currentUserService.TenantId;
                    var tenantUsers = await _context.Users
                        .Where(u => u.TenantId == tenantId)
                        .Select(u => new { u.Id, u.FullName })
                        .ToListAsync(ct);
                        
                    foreach(var u in tenantUsers) usersToSync.Add((u.Id, u.FullName));
                }

                // Execute sequentially to avoid DbContext threading issues
                var results = new List<(string Id, string Name, List<GoogleCalendarEventDto> Events)>();
                
                foreach (var u in usersToSync)
                {
                    try 
                    {
                        _logger.LogInformation("Fetching Google Calendar events for user {UserId} ({Name}) between {Start} and {End}", u.Id, u.Name, start, end);
                        var events = await _calendarService.GetEventsAsync(u.Id, start, end);
                        _logger.LogInformation("Found {Count} Google Calendar events for user {UserId}", events.Count, u.Id);
                        results.Add((u.Id, u.Name, events));
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error fetching Google Calendar events for user {UserId}", u.Id);
                        results.Add((u.Id, u.Name, new List<GoogleCalendarEventDto>()));
                    }
                }

                foreach (var res in results)
                {
                    foreach (var gEvent in res.Events)
                    {
                        if (dtos.Any(d => d.ExternalEventId == gEvent.Id)) continue;
                        
                        if (gEvent.Start != null && gEvent.End != null) 
                        {
                            var gStart = gEvent.Start.Value;
                            var gEnd = gEvent.End.Value;

                            dtos.Add(new AppointmentDto
                            {
                                Id = Guid.Empty,
                                PatientId = Guid.Empty,
                                PatientName = string.IsNullOrEmpty(gEvent.Summary) ? $"Google ({res.Name})" : $"{gEvent.Summary} ({res.Name})",
                                Start = gStart,
                                End = gEnd,
                                Status = AppointmentStatus.Scheduled,
                                Notes = gEvent.Description,
                                ExternalEventId = gEvent.Id,
                                IsGoogleEvent = true,
                                ProfessionalId = res.Id,
                                ProfessionalName = res.Name
                            });
                        }
                    }
                }
            }
            catch (Exception) { /* Fail silently to not block local usage */ }

            var dtosWithSessions = new List<AppointmentDto>();
            foreach (var d in dtos)
            {
                var plan = await _context.PatientPlans
                    .Where(pp => pp.PatientId == d.PatientId && pp.Active)
                    .OrderByDescending(pp => pp.StartDate)
                    .Select(pp => new { pp.UsedSessions, pp.TotalSessions })
                    .FirstOrDefaultAsync(ct);
                
                if (plan != null)
                {
                    d.UsedSessions = plan.UsedSessions;
                    d.TotalSessions = plan.TotalSessions;
                }
                dtosWithSessions.Add(d);
            }

            return dtosWithSessions.OrderBy(x => x.Start).ToList();
        }

        public async Task<List<AppointmentDto>> GetByPatientAsync(Guid patientId, CancellationToken ct = default)
        {
            var query = from a in _context.Appointments.Include(p => p.Patient).Where(a => a.PatientId == patientId)
                        join u in _context.Users on a.ProfessionalId equals u.Id into users
                        from u in users.DefaultIfEmpty()
                        orderby a.Start
                        select new { Appointment = a, ProfName = u.FullName };

            var result = await query.ToListAsync(ct);

            return result.Select(x => {
                var dto = MapToDto(x.Appointment);
                dto.ProfessionalName = x.ProfName;
                return dto;
            }).ToList();
        }

        public async Task SyncExistingAppointmentsWithGoogleAsync(CancellationToken ct = default)
        {
            var userId = _currentUserService.UserId;
            if (string.IsNullOrEmpty(userId)) return;

            // Find all future appointments that don't have an external event ID
            var appointments = await _context.Appointments
                .Include(a => a.Patient)
                .Where(a => a.Start >= DateTime.UtcNow && string.IsNullOrEmpty(a.ExternalEventId))
                .ToListAsync(ct);

            foreach (var appointment in appointments)
            {
                try
                {
                    var prefix = await GetEventTitlePrefixAsync(userId, ct);
                    var title = $"{prefix}: {appointment.Patient?.FullName ?? "Agendamento"}";
                    var description = appointment.Notes ?? await GetEventDescriptionPrefixAsync(userId, "sincronizado", ct);

                    var googleEventId = await _calendarService.CreateEventAsync(userId, title, description, appointment.Start, appointment.End);
                    
                    if (!string.IsNullOrEmpty(googleEventId))
                    {
                        appointment.ExternalEventId = googleEventId;
                    }
                }
                catch (Exception) 
                { 
                    // Log error and continue with next appointment
                }
            }

            await _context.SaveChangesAsync(ct);
        }


        private async Task<AppointmentDto> UpdateRecurringSeriesAsync(Appointment masterAppointment, UpdateAppointmentDto dto, CancellationToken ct)
        {
            _logger.LogInformation("Updating all appointments in recurrence group {GroupId}", masterAppointment.RecurrenceGroupId);
            
            // Get all appointments in the series
            var seriesAppointments = await _context.Appointments
                .Where(a => a.RecurrenceGroupId == masterAppointment.RecurrenceGroupId)
                .ToListAsync(ct);
            
            _logger.LogInformation("Found {Count} appointments in series", seriesAppointments.Count);
            
            // Calculate time difference to maintain relative scheduling
            var timeDiff = dto.Start - masterAppointment.Start;
            
            foreach (var appt in seriesAppointments)
            {
                var oldProfessionalId = appt.ProfessionalId;
                var isProfessionalChanged = oldProfessionalId != dto.ProfessionalId;
                var oldStatus = appt.Status;
                
                // Update fields
                appt.PatientId = dto.PatientId;
                appt.ProfessionalId = dto.ProfessionalId;
                appt.Status = dto.Status;
                appt.Notes = dto.Notes;
                appt.RescheduleReason = dto.RescheduleReason;

                // Session control: Completed or Absent consumes a session!
                if (!IsSessionConsumingStatus(oldStatus) && IsSessionConsumingStatus(appt.Status))
                {
                    var patientPlan = await FindApplicablePatientPlanAsync(appt.PatientId, appt.Start, ct);
                    if (patientPlan != null)
                    {
                        patientPlan.UsedSessions++;
                    }
                }
                else if (IsSessionConsumingStatus(oldStatus) && !IsSessionConsumingStatus(appt.Status))
                {
                    var patientPlan = await FindApplicablePatientPlanAsync(appt.PatientId, appt.Start, ct);
                    if (patientPlan != null && patientPlan.UsedSessions > 0)
                    {
                        patientPlan.UsedSessions--;
                    }
                }
                
                // Adjust start/end times maintaining the same time difference
                if (appt.Id == dto.Id)
                {
                    // This is the one being edited - use exact times
                    appt.Start = dto.Start;
                    appt.End = dto.End;
                }
                else
                {
                    // Other instances - adjust by time difference
                    appt.Start = appt.Start.Add(timeDiff);
                    appt.End = appt.End.Add(timeDiff);
                }
                
                // Sync with Google Calendar
                if (!string.IsNullOrEmpty(appt.ExternalEventId))
                {
                    try
                    {
                        var userId = !string.IsNullOrEmpty(appt.ProfessionalId) ? appt.ProfessionalId : _currentUserService.UserId;
                        
                        if (!string.IsNullOrEmpty(userId))
                        {
                            if (isProfessionalChanged)
                            {
                                // Delete from old calendar and create in new
                                var oldUserId = !string.IsNullOrEmpty(oldProfessionalId) ? oldProfessionalId : _currentUserService.UserId;
                                
                                if (!string.IsNullOrEmpty(oldUserId))
                                {
                                    try
                                    {
                                        await _calendarService.DeleteEventAsync(oldUserId, appt.ExternalEventId);
                                    }
                                    catch (Exception ex) { _logger.LogWarning(ex, "Error deleting event from old calendar"); }
                                }
                                
                                // Create in new calendar
                                var patient = await _context.Patients.FindAsync(new object[] { appt.PatientId }, ct);
                                var prefix = await GetEventTitlePrefixAsync(userId, ct);
                                var title = $"{prefix}: {patient?.FullName ?? "Agendamento"}";
                                var description = appt.Notes ?? await GetEventDescriptionPrefixAsync(userId, "atualizado", ct);
                                
                                var newEventId = await _calendarService.CreateEventAsync(userId, title, description, appt.Start, appt.End);
                                appt.ExternalEventId = newEventId;
                            }
                            else
                            {
                                // Update existing event
                                var patient = await _context.Patients.FindAsync(new object[] { appt.PatientId }, ct);
                                var prefix = await GetEventTitlePrefixAsync(userId, ct);
                                var title = $"{prefix}: {patient?.FullName ?? "Agendamento"}";
                                var description = appt.Notes ?? await GetEventDescriptionPrefixAsync(userId, "atualizado", ct);
                                
                                await _calendarService.UpdateEventAsync(userId, appt.ExternalEventId, title, description, appt.Start, appt.End);
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        _logger.LogError(ex, "Error syncing appointment {Id} with Google Calendar", appt.Id);
                    }
                }
            }
            
            await _context.SaveChangesAsync(ct);
            
            // Return the updated master appointment
            var updated = seriesAppointments.First(a => a.Id == dto.Id);
            return MapToDto(updated);
        }

        private async Task<decimal> ComputeCommissionAsync(Appointment appointment, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(appointment.ProfessionalId))
                return 0m;

            var prof = await _context.Users
                .Where(u => u.Id == appointment.ProfessionalId)
                .Select(u => new { u.CommissionType, u.CommissionValue })
                .FirstOrDefaultAsync(ct);

            if (prof == null || prof.CommissionValue <= 0)
                return 0m;

            if (prof.CommissionType == CommissionType.FixedPerSession)
                return Math.Round(prof.CommissionValue, 2);

            var basePrice = appointment.ServicePrice ?? 0m;
            return Math.Round(basePrice * (prof.CommissionValue / 100m), 2);
        }

        private static bool IsSessionConsumingStatus(AppointmentStatus status)
        {
            return status == AppointmentStatus.Completed || status == AppointmentStatus.Absent;
        }

        private static AppointmentDto MapToDto(Appointment a) => new()
        {
            Id = a.Id,
            PatientId = a.PatientId,
            PatientName = a.Patient?.FullName ?? string.Empty,
            PatientPhone = a.Patient?.Phone,
            Start = a.Start,
            End = a.End,
            Status = a.Status,
            Notes = a.Notes,
            ExternalEventId = a.ExternalEventId,
            IsGoogleEvent = !string.IsNullOrEmpty(a.ExternalEventId),
            ProfessionalId = a.ProfessionalId,
            RecurrenceGroupId = a.RecurrenceGroupId,
            OriginalStart = a.OriginalStart,
            RescheduledAt = a.RescheduledAt,
            RescheduledCount = a.RescheduledCount,
            RescheduleReason = a.RescheduleReason,
            UsedSessions = a.Patient?.PatientPlans?.FirstOrDefault(pp => pp.Active)?.UsedSessions,
            TotalSessions = a.Patient?.PatientPlans?.FirstOrDefault(pp => pp.Active)?.TotalSessions,
            IsHomeCare = a.IsHomeCare,
            HomeCareAddress = a.HomeCareAddress,
            HomeCareDistanceKm = a.HomeCareDistanceKm,
            HomeCareTravelCost = a.HomeCareTravelCost,
            ServiceTypeId = a.ServiceTypeId,
            ServiceTypeName = a.ServiceType?.Name,
            ServiceTypeColor = a.ServiceType?.ColorHex,
            ServicePrice = a.ServicePrice,
            CommissionAmount = a.CommissionAmount
            // ProfessionalName is set by the caller via join
        };

        public async Task<int> GetRecurrenceSeriesCountAsync(Guid appointmentId, CancellationToken ct = default)
        {
            var appointment = await _context.Appointments.FindAsync(new object[] { appointmentId }, ct);
            
            if (appointment == null || !appointment.RecurrenceGroupId.HasValue)
                return 1; // Not recurring or not found
            
            return await _context.Appointments
                .CountAsync(a => a.RecurrenceGroupId == appointment.RecurrenceGroupId, ct);
        }

        public async Task<List<AppointmentDto>> GetPendingConfirmationsAsync(DateTime targetDate, CancellationToken ct = default)
        {
            var startOfDate = targetDate.Date;
            var endOfDate = startOfDate.AddDays(1);

            var appointments = await _context.Appointments
                .Include(a => a.Patient)
                .Where(a => a.Start >= startOfDate && a.Start < endOfDate && 
                           (a.Status == AppointmentStatus.Scheduled || a.Status == AppointmentStatus.AwaitingConfirmation))
                .OrderBy(a => a.Start)
                .ToListAsync(ct);

            return appointments.Select(MapToDto).ToList();
        }

        private async Task<PatientPlan?> FindApplicablePatientPlanAsync(Guid patientId, DateTime appointmentDate, CancellationToken ct = default)
        {
            var apptDateOnly = appointmentDate.Date;

            // 1. Prioriza plano ativo cuja vigência [StartDate, EndDate] cubra a data exata do atendimento
            var planInPeriod = await _context.PatientPlans
                .Where(pp => pp.PatientId == patientId && 
                             pp.Active &&
                             pp.StartDate.Date <= apptDateOnly &&
                             (!pp.EndDate.HasValue || pp.EndDate.Value.Date >= apptDateOnly))
                .OrderByDescending(pp => pp.StartDate)
                .FirstOrDefaultAsync(ct);

            if (planInPeriod != null)
            {
                return planInPeriod;
            }

            // 2. Fallback resiliente: se não houver cobertura estrita, busca o plano ativo mais recente
            return await _context.PatientPlans
                .Where(pp => pp.PatientId == patientId && pp.Active)
                .OrderByDescending(pp => pp.StartDate)
                .FirstOrDefaultAsync(ct);
        }
    }
}
