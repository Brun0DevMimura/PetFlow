using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Domain.Enums;
using PetFlow.Shared.DTOs.Appointments;
using PetFlow.Shared.DTOs.Dashboard;
using PetFlow.Shared.DTOs.Patients;
using PetFlow.Shared.Utils;

namespace PetFlow.Infrastructure.Services
{
    public class DashboardService : IDashboardService
    {
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;

        public DashboardService(IPetFlowDbContext context, ICurrentUserService currentUserService)
        {
            _context = context;
            _currentUserService = currentUserService;
        }

        private async Task<string> GetTenantTimeZoneIdAsync(CancellationToken ct = default)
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

        public async Task<DashboardSummaryDto> GetSummaryAsync(string? professionalId = null, bool includeFinance = true, CancellationToken ct = default)
        {
            var timeZoneId = await GetTenantTimeZoneIdAsync(ct);
            var today = TimeZoneHelper.GetTodayDate(timeZoneId);
            var tomorrow = today.AddDays(1);
            var filterByProf = !string.IsNullOrWhiteSpace(professionalId);

            // Base query de agendamentos com filtro opcional por profissional (P1 / TH2-14)
            var baseAppts = _context.Appointments.AsQueryable();
            if (filterByProf)
            {
                baseAppts = baseAppts.Where(a => a.ProfessionalId == professionalId);
            }

            // 1. Agendamentos de Hoje
            var todayQuery = from a in baseAppts
                             .Include(a => a.Patient)
                             .Where(a => a.Start >= today && a.Start < tomorrow)
                             join u in _context.Users on a.ProfessionalId equals u.Id into users
                             from u in users.DefaultIfEmpty()
                             orderby a.Start
                             select new { Appointment = a, ProfName = u.FullName };

            var todayResult = await todayQuery.ToListAsync(ct);
            var todayDtos = todayResult.Select(x => MapToAppointmentDto(x.Appointment, x.ProfName)).ToList();

            // 2. Confirmações de Amanhã
            var afterTomorrow = tomorrow.AddDays(1);
            var tomorrowQuery = from a in baseAppts
                                .Include(a => a.Patient)
                                .Where(a => a.Start >= tomorrow && a.Start < afterTomorrow &&
                                           (a.Status == AppointmentStatus.Scheduled || a.Status == AppointmentStatus.AwaitingConfirmation))
                                join u in _context.Users on a.ProfessionalId equals u.Id into users
                                from u in users.DefaultIfEmpty()
                                orderby a.Start
                                select new { Appointment = a, ProfName = u.FullName };

            var tomorrowResult = await tomorrowQuery.ToListAsync(ct);
            var tomorrowDtos = tomorrowResult.Select(x => MapToAppointmentDto(x.Appointment, x.ProfName)).ToList();

            // 3. Pacientes (Totais, Aniversariantes, Radar) — filtrados pelos pacientes atendidos pelo profissional quando aplicável
            var patientsQuery = _context.Patients.AsQueryable();
            if (filterByProf)
            {
                var profPatientIds = await baseAppts
                    .Select(a => a.PatientId)
                    .Distinct()
                    .ToListAsync(ct);
                patientsQuery = patientsQuery.Where(p => profPatientIds.Contains(p.Id));
            }

            var allPatients = await patientsQuery
                .Select(p => new
                {
                    p.Id,
                    p.FullName,
                    p.Nickname,
                    p.Phone,
                    p.BirthDate,
                    p.Active
                })
                .ToListAsync(ct);

            var totalPatientsCount = allPatients.Count;
            var activePatientsCount = allPatients.Count(p => p.Active);

            // Aniversários da Semana e do Mês
            var currentDayOfWeek = (int)today.DayOfWeek;
            var startOfWeek = today.AddDays(-currentDayOfWeek);
            var endOfWeek = startOfWeek.AddDays(6);

            var birthdayPatientsWeek = allPatients.Where(p =>
            {
                if (!p.BirthDate.HasValue) return false;
                int month = p.BirthDate.Value.Month;
                int day = p.BirthDate.Value.Day;
                if (month == 2 && day == 29 && !DateTime.IsLeapYear(today.Year)) day = 28;
                DateTime bdayThisYear = new DateTime(today.Year, month, day);

                if (startOfWeek.Year != endOfWeek.Year)
                {
                    if (month == 12) bdayThisYear = new DateTime(startOfWeek.Year, month, day);
                    else bdayThisYear = new DateTime(endOfWeek.Year, month, day);
                }
                return bdayThisYear >= startOfWeek && bdayThisYear <= endOfWeek;
            }).Select(p => new PatientDto
            {
                Id = p.Id,
                FullName = p.FullName,
                Nickname = p.Nickname,
                Phone = p.Phone ?? string.Empty,
                BirthDate = p.BirthDate,
                Active = p.Active
            }).ToList();

            var birthdayPatientsMonth = allPatients.Where(p =>
                p.BirthDate.HasValue && p.BirthDate.Value.Month == today.Month
            ).Select(p => new PatientDto
            {
                Id = p.Id,
                FullName = p.FullName,
                Nickname = p.Nickname,
                Phone = p.Phone ?? string.Empty,
                BirthDate = p.BirthDate,
                Active = p.Active
            }).ToList();

            // Radar de Reengajamento: Alunos ativos sem agendamento futuro
            var futureAppointmentsPatientIds = (await _context.Appointments
                .Where(a => a.Start >= today && a.Status != AppointmentStatus.Canceled)
                .Select(a => a.PatientId)
                .Distinct()
                .ToListAsync(ct)).ToHashSet();

            var patientsWithoutAppt = allPatients
                .Where(p => p.Active && !futureAppointmentsPatientIds.Contains(p.Id))
                .Select(p => new PatientDto
                {
                    Id = p.Id,
                    FullName = p.FullName,
                    Nickname = p.Nickname,
                    Phone = p.Phone ?? string.Empty,
                    Active = p.Active
                })
                .ToList();

            // 4. Ocupação Semanal (Segunda a Sábado da semana atual)
            var monday = today.AddDays(today.DayOfWeek == DayOfWeek.Sunday ? -6 : 1 - (int)today.DayOfWeek);
            var sunday = monday.AddDays(6);
            var weekAppts = await baseAppts
                .Where(a => a.Start >= monday && a.Start < sunday.AddDays(1) && a.Status != AppointmentStatus.Canceled)
                .Select(a => new { a.Start, a.Status })
                .ToListAsync(ct);

            var weekOccupancy = Enumerable.Range(0, 6).Select(offset =>
            {
                var d = monday.AddDays(offset);
                var dayAppts = weekAppts.Where(a => a.Start.Date == d.Date).ToList();
                return new DashboardDayOccupancyDto
                {
                    DayName = d.ToString("ddd", new CultureInfo("pt-BR")).ToUpper().TrimEnd('.'),
                    ShortDate = d.ToString("dd/MM"),
                    Date = d,
                    Count = dayAppts.Count,
                    CompletedCount = dayAppts.Count(a => a.Status == AppointmentStatus.Completed),
                    IsToday = d.Date == today
                };
            }).ToList();

            // 5. Contadores Mensais (Mês Atual e Anterior)
            var firstDayCurrentMonth = new DateTime(today.Year, today.Month, 1);
            var firstDayNextMonth = firstDayCurrentMonth.AddMonths(1);
            var firstDayLastMonth = firstDayCurrentMonth.AddMonths(-1);

            var currentMonthApptsQuery = baseAppts.Where(a => a.Start >= firstDayCurrentMonth && a.Start < firstDayNextMonth);
            var appointmentsCurrentMonthCount = await currentMonthApptsQuery.CountAsync(ct);
            var appointmentsCanceledCurrentMonthCount = await currentMonthApptsQuery.CountAsync(a => a.Status == AppointmentStatus.Canceled, ct);

            var appointmentsLastMonthCount = await baseAppts
                .CountAsync(a => a.Start >= firstDayLastMonth && a.Start < firstDayCurrentMonth, ct);

            // 6. Mensalidades e Receitas (ocultados server-side se o perfil não tiver acesso ao Financeiro)
            int pendingPaymentsCount = 0;
            int overduePaymentsCount = 0;
            decimal monthlyRevenuePaid = 0;
            decimal monthlyRevenuePending = 0;

            if (includeFinance)
            {
                var pendingPayments = await _context.Payments
                    .Select(p => new { p.Status, p.Amount })
                    .ToListAsync(ct);

                pendingPaymentsCount = pendingPayments.Count(p => p.Status == PaymentStatus.Pending);
                overduePaymentsCount = pendingPayments.Count(p => p.Status == PaymentStatus.Overdue);
                monthlyRevenuePaid = pendingPayments.Where(p => p.Status == PaymentStatus.Paid).Sum(p => p.Amount);
                monthlyRevenuePending = pendingPayments.Where(p => p.Status != PaymentStatus.Paid && p.Status != PaymentStatus.Canceled).Sum(p => p.Amount);
            }

            return new DashboardSummaryDto
            {
                TodayAppointments = todayDtos,
                AppointmentsTodayCount = todayDtos.Count,
                TodayCompletedCount = todayDtos.Count(a => a.Status == AppointmentStatus.Completed),
                TotalPatientsCount = totalPatientsCount,
                ActivePatientsCount = activePatientsCount,
                BirthdayPatientsWeek = birthdayPatientsWeek,
                BirthdayPatientsMonth = birthdayPatientsMonth,
                PatientsWithoutAppointment = patientsWithoutAppt.Take(4).ToList(),
                PatientsWithoutAppointmentCount = patientsWithoutAppt.Count,
                TotalWeekAppointments = weekAppts.Count,
                WeekOccupancy = weekOccupancy,
                AppointmentsCurrentMonthCount = appointmentsCurrentMonthCount,
                AppointmentsCanceledCurrentMonthCount = appointmentsCanceledCurrentMonthCount,
                AppointmentsLastMonthCount = appointmentsLastMonthCount,
                PendingPaymentsCount = pendingPaymentsCount,
                OverduePaymentsCount = overduePaymentsCount,
                MonthlyRevenuePaid = monthlyRevenuePaid,
                MonthlyRevenuePending = monthlyRevenuePending,
                TomorrowAppointments = tomorrowDtos
            };
        }

        private static AppointmentDto MapToAppointmentDto(Appointment a, string? profName) => new()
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
            ProfessionalName = profName,
            RecurrenceGroupId = a.RecurrenceGroupId,
            OriginalStart = a.OriginalStart,
            RescheduledAt = a.RescheduledAt,
            RescheduledCount = a.RescheduledCount,
            RescheduleReason = a.RescheduleReason
        };
    }
}
