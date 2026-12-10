using System;

namespace PetFlow.Shared.DTOs.System
{
    public class SystemHealthDto
    {
        public long DbPingMs { get; set; }
        public int DbActiveConnections { get; set; }
        public string DbVersion { get; set; } = string.Empty;
        public long DbSizeBytes { get; set; }
        public string DbSizeFormatted { get; set; } = "0 MB";

        // Memória do processo .NET
        public long MemoryUsageBytes { get; set; }
        public string MemoryUsageFormatted { get; set; } = "0 MB";
        public TimeSpan ProcessUptime { get; set; }
        public string ProcessUptimeFormatted { get; set; } = "0m";

        // TH2-18: Telemetria de Host/Container (CPU, Memória RAM, Disco)
        public int CpuCores { get; set; }
        public double CpuUsagePercent { get; set; }
        public long TotalRamBytes { get; set; }
        public long UsedRamBytes { get; set; }
        public string RamUsageFormatted { get; set; } = "-";
        public double RamUsagePercent { get; set; }
        public long DiskTotalBytes { get; set; }
        public long DiskFreeBytes { get; set; }
        public long DiskUsedBytes => Math.Max(0, DiskTotalBytes - DiskFreeBytes);
        public string DiskUsageFormatted { get; set; } = "-";
        public double DiskUsagePercent { get; set; }

        public string EnvironmentName { get; set; } = string.Empty;
        public string DotNetVersion { get; set; } = string.Empty;
        public string OsPlatform { get; set; } = string.Empty;

        public int ActiveTenantsCount { get; set; }
        public int QuarantineTenantsCount { get; set; }
        public int TotalPatientsCount { get; set; }
        public int TotalAppointmentsCount { get; set; }

        public DateTime CheckedAt { get; set; } = DateTime.UtcNow;
    }
}
