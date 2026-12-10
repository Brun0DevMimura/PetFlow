using System.Collections.Generic;

namespace PetFlow.Shared.DTOs.Dashboard
{
    public class DashboardChartsDto
    {
        public List<DashboardChartPointDto> MonthlySeries { get; set; } = new();
        public List<DashboardChartPointDto> AnnualSeries { get; set; } = new();
    }

    public class DashboardChartPointDto
    {
        public string Label { get; set; } = string.Empty;
        public int AppointmentsCount { get; set; }
        public int CompletedCount { get; set; }
        public int CanceledCount { get; set; }
    }
}
