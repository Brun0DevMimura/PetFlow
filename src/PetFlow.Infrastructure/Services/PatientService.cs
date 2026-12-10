using FluentValidation;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Patients;

namespace PetFlow.Infrastructure.Services
{
    public class PatientService : IPatientService
    {
        private readonly IPetFlowDbContext _context;
        private readonly IValidator<CreatePatientDto> _createValidator;
        private readonly IValidator<UpdatePatientDto> _updateValidator;

        private readonly IAuditLogService _auditLogService;
        private readonly ICurrentUserService? _currentUserService;
        private readonly IGoogleCalendarService? _calendarService;

        public PatientService(
            IPetFlowDbContext context,
            IValidator<CreatePatientDto> createValidator,
            IValidator<UpdatePatientDto> updateValidator,
            IAuditLogService auditLogService,
            ICurrentUserService? currentUserService = null,
            IGoogleCalendarService? calendarService = null)
        {
            _context = context;
            _createValidator = createValidator;
            _updateValidator = updateValidator;
            _auditLogService = auditLogService;
            _currentUserService = currentUserService;
            _calendarService = calendarService;
        }

        public async Task<Guid> CreatePatientAsync(CreatePatientDto dto, CancellationToken ct = default)
        {
            NormalizePatientDto(dto);

            var validationResult = await _createValidator.ValidateAsync(dto, ct);
            if (!validationResult.IsValid)
            {
                throw new InvalidOperationException(validationResult.Errors.First().ErrorMessage);
            }

            var patient = new Patient
            {
                FullName = dto.FullName!,
                Nickname = dto.Nickname,
                Email = dto.Email,
                Phone = dto.Phone!,
                CPF = dto.CPF,
                BirthDate = dto.BirthDate,
                Address = dto.Address,
                Number = dto.Number,
                Complement = dto.Complement,
                Neighborhood = dto.Neighborhood,
                City = dto.City,
                State = dto.State,
                UF = dto.UF,
                Country = dto.Country,
                ZipCode = dto.ZipCode,
                EmergencyPhone = dto.EmergencyPhone,
                EmergencyContactName = dto.EmergencyContactName,
                LandlinePhone = dto.LandlinePhone,
                RG = dto.RG,
                Gender = dto.Gender,
                BloodType = dto.BloodType,
                ClinicalHistory = dto.ClinicalHistory,
                Cid10Codes = dto.Cid10Codes,
                PartnerClinicId = dto.PartnerClinicId,
                Active = true,
                CreatedAt = DateTime.UtcNow
            };

            _context.Patients.Add(patient);
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Create", "Patient", patient.Id.ToString(), $"Paciente {patient.FullName} criado.", null, patient);

            return patient.Id;
        }

        public async Task UpdatePatientAsync(UpdatePatientDto dto, CancellationToken ct = default)
        {
            NormalizePatientDto(dto);

            var validationResult = await _updateValidator.ValidateAsync(dto, ct);
            if (!validationResult.IsValid)
            {
                throw new InvalidOperationException(validationResult.Errors.First().ErrorMessage);
            }

            var patient = await _context.Patients.FindAsync(new object[] { dto.Id }, ct);
            
            if (patient == null)
                throw new KeyNotFoundException($"Patient with ID {dto.Id} not found.");

            var oldValues = new { patient.FullName, patient.Email, patient.Phone, patient.CPF, patient.BirthDate, patient.Address, patient.Active };
            
            patient.FullName = dto.FullName!;
            patient.Nickname = dto.Nickname;
            patient.Email = dto.Email;
            patient.Phone = dto.Phone!;
            patient.CPF = dto.CPF;
            patient.BirthDate = dto.BirthDate;
            patient.Address = dto.Address;
            patient.Number = dto.Number;
            patient.Complement = dto.Complement;
            patient.Neighborhood = dto.Neighborhood;
            patient.City = dto.City;
            patient.State = dto.State;
            patient.UF = dto.UF;
            patient.Country = dto.Country;
            patient.ZipCode = dto.ZipCode;
            patient.EmergencyPhone = dto.EmergencyPhone;
            patient.EmergencyContactName = dto.EmergencyContactName;
            patient.LandlinePhone = dto.LandlinePhone;
            patient.RG = dto.RG;
            patient.Gender = dto.Gender;
            patient.BloodType = dto.BloodType;
            patient.ClinicalHistory = dto.ClinicalHistory;
            patient.Cid10Codes = dto.Cid10Codes;
            patient.PartnerClinicId = dto.PartnerClinicId;
            patient.Active = dto.Active;

            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Update", "Patient", patient.Id.ToString(), $"Paciente {patient.FullName} atualizado.", oldValues, patient);
        }

        public async Task DeletePatientAsync(Guid id, CancellationToken ct = default)
        {
            var patient = await _context.Patients.FindAsync(new object[] { id }, ct);
            
            if (patient == null)
                throw new KeyNotFoundException($"Patient with ID {id} not found.");

            var description = $"Paciente {patient.FullName} excluído (Soft Delete).";
            
            // Soft delete: preserva histórico de evoluções, agendamentos, pagamentos e prontuário
            patient.IsDeleted = true;
            patient.Active = false;
            patient.DeletedAt = DateTime.UtcNow;
            patient.DeletedByUserId = _currentUserService?.UserId;

            // Cancela agendamentos futuros para liberar os horários na agenda
            var futureAppointments = await _context.Appointments
                .Where(a => a.PatientId == id && a.Start >= DateTime.UtcNow && a.Status == AppointmentStatus.Scheduled)
                .ToListAsync(ct);

            foreach (var appt in futureAppointments)
            {
                appt.Status = AppointmentStatus.Canceled;
                appt.Notes = string.IsNullOrEmpty(appt.Notes)
                    ? "Cancelado automaticamente pela inativação/exclusão do paciente."
                    : $"{appt.Notes} (Cancelado automaticamente pela inativação/exclusão do paciente.)";

                if (!string.IsNullOrEmpty(appt.ExternalEventId) && _calendarService != null)
                {
                    try
                    {
                        var userId = !string.IsNullOrEmpty(appt.ProfessionalId) ? appt.ProfessionalId : _currentUserService?.UserId;
                        if (!string.IsNullOrEmpty(userId))
                        {
                            await _calendarService.DeleteEventAsync(userId, appt.ExternalEventId);
                            appt.ExternalEventId = null;
                        }
                    }
                    catch
                    {
                        // Não interrompe o fluxo se a API do Google falhar
                    }
                }
            }

            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Delete", "Patient", id.ToString(), description, patient, null);
        }

        public async Task RestorePatientAsync(Guid id, CancellationToken ct = default)
        {
            var patient = await _context.Patients
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(p => p.Id == id && (_currentUserService == null || p.TenantId == _currentUserService.TenantId), ct);

            if (patient == null)
                throw new KeyNotFoundException($"Patient with ID {id} not found.");

            patient.IsDeleted = false;
            patient.Active = true;
            patient.DeletedAt = null;
            patient.DeletedByUserId = null;

            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Restore", "Patient", id.ToString(), $"Paciente {patient.FullName} restaurado.", null, patient);
        }

        public async Task<List<PatientDto>> GetPatientsAsync(CancellationToken ct = default)
        {
            var patients = await _context.Patients
                .OrderBy(p => p.FullName)
                .Select(p => new PatientDto
                {
                    Id = p.Id,
                    FullName = p.FullName,
                    Nickname = p.Nickname,
                    Email = p.Email,
                    Phone = p.Phone,
                    CPF = p.CPF,
                    BirthDate = p.BirthDate,
                    Address = p.Address,
                    Number = p.Number,
                    Complement = p.Complement,
                    Neighborhood = p.Neighborhood,
                    City = p.City,
                    State = p.State,
                    UF = p.UF,
                    Country = p.Country,
                    ZipCode = p.ZipCode,
                    EmergencyPhone = p.EmergencyPhone,
                    EmergencyContactName = p.EmergencyContactName,
                    LandlinePhone = p.LandlinePhone,
                    RG = p.RG,
                    Gender = p.Gender,
                    BloodType = p.BloodType,
                    ClinicalHistory = p.ClinicalHistory,
                    Cid10Codes = p.Cid10Codes,
                    PartnerClinicId = p.PartnerClinicId,
                    PartnerClinicName = p.PartnerClinic != null ? p.PartnerClinic.Name : null,
                    Active = p.Active,
                    CreatedAt = p.CreatedAt,
                    ActivePlanNames = p.PatientPlans
                        .Where(pp => pp.Active)
                        .Select(pp => pp.Plan!.Name)
                        .ToList(),
                    NextAppointment = _context.Appointments
                        .Where(a => a.PatientId == p.Id && a.Start >= DateTime.UtcNow && a.Status != AppointmentStatus.Canceled)
                        .OrderBy(a => a.Start)
                        .Select(a => (DateTime?)a.Start)
                        .FirstOrDefault()
                })
                .ToListAsync(ct);

            // Compute attendance summary efficiently per patient
            var apptSummaries = await _context.Appointments
                .GroupBy(a => a.PatientId)
                .Select(g => new
                {
                    PatientId = g.Key,
                    Completed = g.Count(a => a.Status == AppointmentStatus.Completed),
                    Absent = g.Count(a => a.Status == AppointmentStatus.Absent),
                    Rescheduled = g.Count(a => a.Status == AppointmentStatus.Rescheduled || a.RescheduledCount > 0),
                    Canceled = g.Count(a => a.Status == AppointmentStatus.Canceled)
                })
                .ToDictionaryAsync(x => x.PatientId, ct);

            // TH2-10: Consulta única (sem N+1) de pacientes que possuem contrato assinado
            var signedContractPatientIds = (await _context.PatientContracts
                .Where(c => !string.IsNullOrEmpty(c.SignatureDataUrl))
                .Select(c => c.PatientId)
                .Distinct()
                .ToListAsync(ct))
                .ToHashSet();

            foreach (var p in patients)
            {
                p.HasSignedContract = signedContractPatientIds.Contains(p.Id);
                if (apptSummaries.TryGetValue(p.Id, out var s))
                {
                    var totalClasses = s.Completed + s.Absent;
                    p.AttendanceSummary = new PatientAttendanceSummaryDto
                    {
                        TotalCompleted = s.Completed,
                        TotalAbsent = s.Absent,
                        TotalRescheduled = s.Rescheduled,
                        TotalCanceled = s.Canceled,
                        AttendanceRate = totalClasses > 0 ? (int)Math.Round((double)s.Completed / totalClasses * 100) : 100
                    };
                }
                else
                {
                    p.AttendanceSummary = new PatientAttendanceSummaryDto { AttendanceRate = 100 };
                }
            }

            return patients;
        }

        public async Task<PatientDto?> GetPatientByIdAsync(Guid id, CancellationToken ct = default)
        {
            var patient = await _context.Patients
                .Include(p => p.PartnerClinic)
                .FirstOrDefaultAsync(p => p.Id == id, ct);
            if (patient == null) return null;

            var appts = await _context.Appointments
                .Where(a => a.PatientId == id)
                .Select(a => new { a.Status, a.RescheduledCount })
                .ToListAsync(ct);

            var completed = appts.Count(a => a.Status == AppointmentStatus.Completed);
            var absent = appts.Count(a => a.Status == AppointmentStatus.Absent);
            var rescheduled = appts.Count(a => a.Status == AppointmentStatus.Rescheduled || a.RescheduledCount > 0);
            var canceled = appts.Count(a => a.Status == AppointmentStatus.Canceled);
            var totalClasses = completed + absent;

            var summary = new PatientAttendanceSummaryDto
            {
                TotalCompleted = completed,
                TotalAbsent = absent,
                TotalRescheduled = rescheduled,
                TotalCanceled = canceled,
                AttendanceRate = totalClasses > 0 ? (int)Math.Round((double)completed / totalClasses * 100) : 100
            };

            return new PatientDto
            {
                Id = patient.Id,
                FullName = patient.FullName,
                Nickname = patient.Nickname,
                Email = patient.Email,
                Phone = patient.Phone,
                CPF = patient.CPF,
                BirthDate = patient.BirthDate,
                Address = patient.Address,
                Number = patient.Number,
                Complement = patient.Complement,
                Neighborhood = patient.Neighborhood,
                City = patient.City,
                State = patient.State,
                UF = patient.UF,
                Country = patient.Country,
                ZipCode = patient.ZipCode,
                EmergencyPhone = patient.EmergencyPhone,
                EmergencyContactName = patient.EmergencyContactName,
                LandlinePhone = patient.LandlinePhone,
                RG = patient.RG,
                Gender = patient.Gender,
                BloodType = patient.BloodType,
                ClinicalHistory = patient.ClinicalHistory,
                Cid10Codes = patient.Cid10Codes,
                PartnerClinicId = patient.PartnerClinicId,
                PartnerClinicName = patient.PartnerClinic?.Name,
                Active = patient.Active,
                CreatedAt = patient.CreatedAt,
                ActivePlanNames = _context.PatientPlans
                    .Where(pp => pp.PatientId == id && pp.Active)
                    .Select(pp => pp.Plan!.Name)
                    .ToList(),
                NextAppointment = _context.Appointments
                    .Where(a => a.PatientId == id && a.Start >= DateTime.UtcNow && a.Status != AppointmentStatus.Canceled)
                    .OrderBy(a => a.Start)
                    .Select(a => (DateTime?)a.Start)
                    .FirstOrDefault(),
                AttendanceSummary = summary
            };
        }

        public async Task<ImportPatientsResult> ImportPatientsAsync(List<CreatePatientDto> patients, CancellationToken ct = default)
        {
            var result = new ImportPatientsResult
            {
                TotalProcessed = patients.Count
            };

            int lineNumber = 2; // Data starts at line 2

            foreach (var patientDto in patients)
            {
                var patient = new Patient();
                try
                {
                    NormalizePatientDto(patientDto);

                    var validationResult = await _createValidator.ValidateAsync(patientDto, ct);
                    if (!validationResult.IsValid)
                    {
                        var firstError = validationResult.Errors.First();
                        result.Errors.Add(new ImportError { 
                            LineNumber = lineNumber, 
                            PatientName = patientDto.FullName ?? "N/A", 
                            PropertyName = firstError.PropertyName,
                            ErrorMessage = firstError.ErrorMessage 
                        });
                        result.ErrorCount++; 
                        lineNumber++; 
                        continue;
                    }

                    patient.FullName = patientDto.FullName!;
                    patient.Nickname = patientDto.Nickname;
                    patient.Email = patientDto.Email;
                    patient.Phone = patientDto.Phone!;
                    patient.CPF = patientDto.CPF;
                    patient.BirthDate = patientDto.BirthDate;
                    patient.Address = patientDto.Address;
                    patient.Number = patientDto.Number;
                    patient.Complement = patientDto.Complement;
                    patient.Neighborhood = patientDto.Neighborhood;
                    patient.City = patientDto.City;
                    patient.State = patientDto.State;
                    patient.UF = patientDto.UF;
                    patient.Country = patientDto.Country;
                    patient.ZipCode = patientDto.ZipCode;
                    patient.EmergencyPhone = patientDto.EmergencyPhone;
                    patient.EmergencyContactName = patientDto.EmergencyContactName;
                    patient.LandlinePhone = patientDto.LandlinePhone;
                    patient.RG = patientDto.RG;
                    patient.Gender = patientDto.Gender;
                    patient.BloodType = patientDto.BloodType;
                    patient.ClinicalHistory = patientDto.ClinicalHistory;
                    patient.Cid10Codes = patientDto.Cid10Codes;
                    patient.Active = true;
                    patient.CreatedAt = DateTime.UtcNow;

                    _context.Patients.Add(patient);
                    await _context.SaveChangesAsync(ct);
                    result.SuccessCount++;
                }
                catch (Exception ex)
                {
                    var errorMessage = ex.InnerException?.Message ?? ex.Message;
                    
                    // Translate common database errors
                    if (errorMessage.Contains("Data too long for column 'Country'"))
                        errorMessage = $"O campo 'País' excede o limite de 100 caracteres. Valor enviado: {patientDto.Country}";
                    else if (errorMessage.Contains("Data too long for column 'FullName'"))
                        errorMessage = $"O campo 'Nome' excede o limite de 100 caracteres. Valor enviado: {patientDto.FullName}";
                    else if (errorMessage.Contains("Data too long for column 'ClinicalHistory'"))
                        errorMessage = "O campo 'Histórico Clínico' excede o limite de 1000 caracteres.";
                    else if (errorMessage.Contains("Duplicate entry") && errorMessage.Contains("FullName"))
                        errorMessage = $"Já existe um paciente com este nome: {patientDto.FullName}";
                    else if (errorMessage.Contains("Duplicate entry") && errorMessage.Contains("Phone"))
                        errorMessage = $"Já existe um paciente com este telefone: {patientDto.Phone}";

                    result.Errors.Add(new ImportError { 
                        LineNumber = lineNumber, 
                        PatientName = patientDto.FullName ?? "N/A", 
                        ErrorMessage = errorMessage
                    });
                    result.ErrorCount++;
                    
                    if (patient != null && _context.Entry(patient).State != EntityState.Detached)
                    {
                        _context.Entry(patient).State = EntityState.Detached;
                    }
                }
                lineNumber++;
            }

            return result;
        }

        private void NormalizePatientDto(CreatePatientDto dto)
        {
            if (dto == null) return;

            // Basic Trim and Truncate for text fields
            dto.FullName = Truncate(dto.FullName?.Trim(), 100) ?? string.Empty;
            dto.Nickname = Truncate(dto.Nickname?.Trim(), 50);
            dto.Email = Truncate(dto.Email?.Trim().ToLowerInvariant(), 100);
            dto.EmergencyContactName = Truncate(dto.EmergencyContactName?.Trim(), 100);
            
            // Numeric-only fields (Remove all formatting)
            dto.Phone = Truncate(OnlyDigits(dto.Phone), 20) ?? string.Empty;
            dto.EmergencyPhone = Truncate(OnlyDigits(dto.EmergencyPhone), 20);
            dto.LandlinePhone = Truncate(OnlyDigits(dto.LandlinePhone), 20);
            dto.CPF = Truncate(OnlyDigits(dto.CPF), 14);
            dto.ZipCode = Truncate(OnlyDigits(dto.ZipCode), 20);

            // Alphanumeric fields
            dto.RG = Truncate(OnlyAlphanumeric(dto.RG?.ToUpperInvariant()), 20);
            dto.UF = Truncate(OnlyAlphanumeric(dto.UF?.ToUpperInvariant()), 2);
            
            // Standardize Blood Type (No spaces, Upper)
            if (!string.IsNullOrEmpty(dto.BloodType))
            {
                dto.BloodType = Truncate(dto.BloodType.Replace(" ", "").ToUpperInvariant(), 10);
            }

            // Address and other text fields
            dto.Gender = Truncate(dto.Gender?.Trim(), 50);
            dto.Address = Truncate(dto.Address?.Trim(), 200);
            dto.Number = Truncate(dto.Number?.Trim(), 20);
            dto.Complement = Truncate(dto.Complement?.Trim(), 100);
            dto.Neighborhood = Truncate(dto.Neighborhood?.Trim(), 100);
            dto.City = Truncate(dto.City?.Trim(), 100);
            dto.State = Truncate(dto.State?.Trim(), 100);
            dto.Country = Truncate(dto.Country?.Trim(), 100);
            dto.ClinicalHistory = Truncate(dto.ClinicalHistory?.Trim(), 1000);
            dto.Cid10Codes = Truncate(dto.Cid10Codes?.Trim(), 2000);
        }

        private string? OnlyDigits(string? value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return new string(value.Where(char.IsDigit).ToArray());
        }

        private string? OnlyAlphanumeric(string? value)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return new string(value.Where(char.IsLetterOrDigit).ToArray());
        }

        private string? Truncate(string? value, int maxLength)
        {
            if (string.IsNullOrEmpty(value)) return value;
            return value.Length <= maxLength ? value : value.Substring(0, maxLength);
        }
    }
}
