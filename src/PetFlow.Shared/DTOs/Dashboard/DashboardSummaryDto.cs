using System;
using System.Collections.Generic;
using PetFlow.Shared.DTOs.Appointments;
using PetFlow.Shared.DTOs.Patients;

namespace PetFlow.Shared.DTOs.Dashboard
{
    public class DashboardSummaryDto
    {
        public List<AppointmentDto> TodayAppointments { get; set; } = new();
        public int AppointmentsTodayCount { get; set; }
        public int TodayCompletedCount { get; set; }

        public int TotalPatientsCount { get; set; }
        public int ActivePatientsCount { get; set; }

        public List<PatientDto> BirthdayPatientsWeek { get; set; } = new();
        public List<PatientDto> BirthdayPatientsMonth { get; set; } = new();

        public List<PatientDto> PatientsWithoutAppointment { get; set; } = new();
        public int PatientsWithoutAppointmentCount { get; set; }

        public int TotalWeekAppointments { get; set; }
        public List<DashboardDayOccupancyDto> WeekOccupancy { get; set; } = new();

        public int AppointmentsCurrentMonthCount { get; set; }
        public int AppointmentsCanceledCurrentMonthCount { get; set; }
        public int AppointmentsLastMonthCount { get; set; }

        public int PendingPaymentsCount { get; set; }
        public int OverduePaymentsCount { get; set; }
        public decimal MonthlyRevenuePaid { get; set; }
        public decimal MonthlyRevenuePending { get; set; }

        public List<AppointmentDto> TomorrowAppointments { get; set; } = new();
    }

    public class DashboardDayOccupancyDto
    {
        public string DayName { get; set; } = "";
        public string ShortDate { get; set; } = "";
        public DateTime Date { get; set; }
        public int Count { get; set; }
        public int CompletedCount { get; set; }
        public bool IsToday { get; set; }
    }
}
