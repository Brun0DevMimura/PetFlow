using System;
using System.Data;
using System.Data.Common;
using System.Diagnostics;
using System.Globalization;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Infrastructure.Data;
using PetFlow.Shared.DTOs.System;

namespace PetFlow.Api.Controllers
{
    [ApiController]
    [Route("api/system")]
    [Authorize(Roles = "SuperAdmin")]
    public class SystemTelemetryController : ControllerBase
    {
        private static readonly DateTime _FallbackStartTimeUtc = DateTime.UtcNow;
        private readonly PetFlowDbContext _context;
        private readonly ILogger<SystemTelemetryController> _logger;

        public SystemTelemetryController(PetFlowDbContext context, ILogger<SystemTelemetryController> logger)
        {
            _context = context;
            _logger = logger;
        }

        [HttpGet("telemetry")]
        public async Task<ActionResult<SystemHealthDto>> GetTelemetry()
        {
            long pingMs = 1;
            int activeConnections = 1;
            string dbVersion = "MySQL";
            long dbSizeBytes = 0;

            int activeTenants = 0;
            int quarantineTenants = 0;
            int totalPatients = 0;
            int totalAppointments = 0;

            // 1. Métricas Agregadas do SaaS via EF Core (antes de manipular a conexão ADO.NET diretamente)
            try
            {
                var sw = Stopwatch.StartNew();
                activeTenants = await _context.Tenants.IgnoreQueryFilters().CountAsync(t => t.Active && !t.IsInQuarantine);
                sw.Stop();
                pingMs = Math.Max(1, sw.ElapsedMilliseconds);

                quarantineTenants = await _context.Tenants.IgnoreQueryFilters().CountAsync(t => t.IsInQuarantine);
                totalPatients = await _context.Patients.IgnoreQueryFilters().CountAsync(p => !p.IsDeleted);
                totalAppointments = await _context.Appointments.IgnoreQueryFilters().CountAsync();
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Telemetry] Aviso ao coletar contadores EF Core.");
            }

            // 2. Conexões ativas, versão e tamanho do banco MySQL via ADO.NET
            try
            {
                var conn = _context.Database.GetDbConnection();
                bool wasClosed = conn.State != ConnectionState.Open;
                if (wasClosed)
                {
                    await conn.OpenAsync();
                }

                try
                {
                    using (var cmdThreads = conn.CreateCommand())
                    {
                        cmdThreads.CommandText = "SHOW STATUS LIKE 'Threads_connected';";
                        using var readerThreads = await cmdThreads.ExecuteReaderAsync();
                        if (await readerThreads.ReadAsync() && readerThreads.FieldCount > 1)
                        {
                            var val = Convert.ToString(readerThreads.GetValue(1), CultureInfo.InvariantCulture);
                            if (int.TryParse(val, NumberStyles.Any, CultureInfo.InvariantCulture, out var parsedThreads) && parsedThreads > 0)
                            {
                                activeConnections = parsedThreads;
                            }
                        }
                    }

                    using (var cmdVersion = conn.CreateCommand())
                    {
                        cmdVersion.CommandText = "SELECT VERSION();";
                        var verObj = await cmdVersion.ExecuteScalarAsync();
                        if (verObj != null && verObj != DBNull.Value)
                        {
                            dbVersion = Convert.ToString(verObj, CultureInfo.InvariantCulture) ?? "MySQL";
                        }
                    }

                    using (var cmdSize = conn.CreateCommand())
                    {
                        cmdSize.CommandText = "SELECT COALESCE(SUM(data_length + index_length), 0) FROM information_schema.TABLES WHERE table_schema = DATABASE();";
                        var sizeObj = await cmdSize.ExecuteScalarAsync();
                        if (sizeObj != null && sizeObj != DBNull.Value)
                        {
                            dbSizeBytes = Convert.ToInt64(sizeObj, CultureInfo.InvariantCulture);
                        }
                    }
                }
                finally
                {
                    if (wasClosed && conn.State == ConnectionState.Open)
                    {
                        await conn.CloseAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Telemetry] Aviso ao coletar métricas do DB.");
            }

            // 3. Métricas do Processo .NET + TH2-18: CPU, Memória RAM e Disco do Servidor
            long memoryBytes = 0;
            TimeSpan uptime = DateTime.UtcNow - _FallbackStartTimeUtc;
            int cpuCores = Environment.ProcessorCount;
            double cpuUsagePercent = 0;
            long totalRamBytes = 0;
            long usedRamBytes = 0;
            long diskTotalBytes = 0;
            long diskFreeBytes = 0;

            try
            {
                using var currentProcess = Process.GetCurrentProcess();
                memoryBytes = currentProcess.WorkingSet64;
                uptime = DateTime.UtcNow - currentProcess.StartTime.ToUniversalTime();
                if (uptime < TimeSpan.Zero)
                {
                    uptime = DateTime.UtcNow - _FallbackStartTimeUtc;
                }

                // Amostragem rápida de CPU (120ms) do processo atual normalizada pelos cores
                var startCpu = currentProcess.TotalProcessorTime;
                var swCpu = Stopwatch.StartNew();
                await Task.Delay(120);
                currentProcess.Refresh();
                swCpu.Stop();
                var cpuDeltaMs = (currentProcess.TotalProcessorTime - startCpu).TotalMilliseconds;
                if (swCpu.ElapsedMilliseconds > 0 && cpuCores > 0)
                {
                    cpuUsagePercent = Math.Round(Math.Clamp(cpuDeltaMs / (swCpu.ElapsedMilliseconds * cpuCores) * 100.0, 0, 100), 1);
                }

                // RAM total disponível para o container/host (.NET GC Memory Info)
                var gcMemInfo = GC.GetGCMemoryInfo();
                totalRamBytes = gcMemInfo.TotalAvailableMemoryBytes;
                usedRamBytes = memoryBytes;

                // Em Linux/Docker tenta ler /proc/meminfo para RAM real do host
                if (System.IO.File.Exists("/proc/meminfo"))
                {
                    var lines = await System.IO.File.ReadAllLinesAsync("/proc/meminfo");
                    long memTotalKb = 0, memAvailKb = 0;
                    foreach (var line in lines)
                    {
                        if (line.StartsWith("MemTotal:"))
                            long.TryParse(new string(line.Where(char.IsDigit).ToArray()), out memTotalKb);
                        else if (line.StartsWith("MemAvailable:"))
                            long.TryParse(new string(line.Where(char.IsDigit).ToArray()), out memAvailKb);
                    }
                    if (memTotalKb > 0)
                    {
                        totalRamBytes = memTotalKb * 1024L;
                        usedRamBytes = Math.Max(0, (memTotalKb - memAvailKb) * 1024L);
                    }
                }

                // Disco raiz onde a aplicação está rodando
                var rootPath = System.IO.Path.GetPathRoot(AppContext.BaseDirectory) ?? "/";
                var drive = new System.IO.DriveInfo(rootPath);
                if (drive.IsReady)
                {
                    diskTotalBytes = drive.TotalSize;
                    diskFreeBytes = drive.AvailableFreeSpace;
                }
            }
            catch
            {
                memoryBytes = GC.GetTotalMemory(false);
            }

            var ramPct = totalRamBytes > 0 ? Math.Round((double)usedRamBytes / totalRamBytes * 100.0, 1) : 0;
            var diskUsed = Math.Max(0, diskTotalBytes - diskFreeBytes);
            var diskPct = diskTotalBytes > 0 ? Math.Round((double)diskUsed / diskTotalBytes * 100.0, 1) : 0;

            var dto = new SystemHealthDto
            {
                DbPingMs = pingMs,
                DbActiveConnections = activeConnections,
                DbVersion = dbVersion,
                DbSizeBytes = dbSizeBytes,
                DbSizeFormatted = FormatBytes(dbSizeBytes),

                MemoryUsageBytes = memoryBytes,
                MemoryUsageFormatted = FormatBytes(memoryBytes),
                ProcessUptime = uptime,
                ProcessUptimeFormatted = FormatTimeSpan(uptime),

                CpuCores = cpuCores,
                CpuUsagePercent = cpuUsagePercent,
                TotalRamBytes = totalRamBytes,
                UsedRamBytes = usedRamBytes,
                RamUsageFormatted = totalRamBytes > 0 ? $"{FormatBytes(usedRamBytes)} / {FormatBytes(totalRamBytes)}" : FormatBytes(memoryBytes),
                RamUsagePercent = ramPct,
                DiskTotalBytes = diskTotalBytes,
                DiskFreeBytes = diskFreeBytes,
                DiskUsageFormatted = diskTotalBytes > 0 ? $"{FormatBytes(diskUsed)} / {FormatBytes(diskTotalBytes)}" : "-",
                DiskUsagePercent = diskPct,

                EnvironmentName = Environment.GetEnvironmentVariable("ASPNETCORE_ENVIRONMENT") ?? "Production",
                DotNetVersion = Environment.Version.ToString(),
                OsPlatform = System.Runtime.InteropServices.RuntimeInformation.OSDescription,

                ActiveTenantsCount = activeTenants,
                QuarantineTenantsCount = quarantineTenants,
                TotalPatientsCount = totalPatients,
                TotalAppointmentsCount = totalAppointments,
                CheckedAt = DateTime.UtcNow
            };

            return Ok(dto);
        }

        private static string FormatBytes(long bytes)
        {
            if (bytes <= 0) return "0 MB";
            double mb = bytes / (1024.0 * 1024.0);
            if (mb >= 1024)
            {
                return $"{(mb / 1024.0).ToString("F2", CultureInfo.InvariantCulture)} GB";
            }
            return $"{mb.ToString("F1", CultureInfo.InvariantCulture)} MB";
        }

        private static string FormatTimeSpan(TimeSpan ts)
        {
            if (ts.TotalDays >= 1)
            {
                return $"{(int)ts.TotalDays}d {ts.Hours}h {ts.Minutes}m";
            }
            if (ts.TotalHours >= 1)
            {
                return $"{(int)ts.TotalHours}h {ts.Minutes}m";
            }
            return $"{Math.Max(0, ts.Minutes)}m {Math.Max(0, ts.Seconds)}s";
        }
    }
}
