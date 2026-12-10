namespace PetFlow.Shared.DTOs.Dashboard
{
    /// <summary>
    /// DASH-02: Indicadores analíticos consolidados de pacientes do estúdio.
    /// </summary>
    public class PatientAnalyticsDto
    {
        public int TotalActivePatients { get; set; }
        public int TotalInactivePatients { get; set; }
        public int PatientsWithActivePlan { get; set; }
        public int PatientsWithoutActivePlan { get; set; }
        public int NewPatientsThisMonth { get; set; }
        public int ChurnRiskCount { get; set; }

        public int TotalCompletedSessions { get; set; }
        public int TotalAbsentSessions { get; set; }
        public int TotalCanceledSessions { get; set; }
        public int TotalRescheduledSessions { get; set; }

        public double PlanAdherenceRate => TotalActivePatients > 0
            ? Math.Round((double)PatientsWithActivePlan / TotalActivePatients * 100, 1)
            : 0;

        public double AttendanceRate => (TotalCompletedSessions + TotalAbsentSessions) > 0
            ? Math.Round((double)TotalCompletedSessions / (TotalCompletedSessions + TotalAbsentSessions) * 100, 1)
            : 100;

        public List<PlanDistributionItemDto> PlanBreakdown { get; set; } = new();
        public List<PatientRetentionAlertDto> ChurnRiskPatients { get; set; } = new();
    }

    public class PlanDistributionItemDto
    {
        public string PlanName { get; set; } = string.Empty;
        public int ActiveCount { get; set; }
        public decimal MonthlyRevenue { get; set; }
    }

    public class PatientRetentionAlertDto
    {
        public Guid PatientId { get; set; }
        public string FullName { get; set; } = string.Empty;
        public string Phone { get; set; } = string.Empty;
        public DateTime? LastAppointment { get; set; }
        public int AbsentCount { get; set; }
    }
}
