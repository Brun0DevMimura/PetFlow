using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;

namespace PetFlow.Infrastructure.BackgroundServices
{
    public class AppointmentStatusSweepService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<AppointmentStatusSweepService> _logger;
        private readonly TimeSpan _checkInterval = TimeSpan.FromHours(1);

        public AppointmentStatusSweepService(IServiceProvider serviceProvider, ILogger<AppointmentStatusSweepService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Appointment Status Sweep Service is starting.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    await SweepAppointmentsAsync(stoppingToken);
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error occurred during appointment sweep.");
                }

                try
                {
                    await Task.Delay(_checkInterval, stoppingToken);
                }
                catch (OperationCanceledException)
                {
                    // Normal shutdown
                    break;
                }
            }

            _logger.LogInformation("Appointment Status Sweep Service is stopping.");
        }

        private async Task SweepAppointmentsAsync(CancellationToken ct)
        {
            using var scope = _serviceProvider.CreateScope();
            var context = scope.ServiceProvider.GetRequiredService<IPetFlowDbContext>();

            // Tomorrow range
            var tomorrow = DateTime.Today.AddDays(1);
            var tomorrowEnd = tomorrow.AddDays(1);

            _logger.LogInformation("Sweeping appointments for {Date}", tomorrow.ToShortDateString());

            var appointmentsToUpdate = await context.Appointments
                .IgnoreQueryFilters()
                .Where(a => a.Start >= tomorrow && a.Start < tomorrowEnd && a.Status == AppointmentStatus.Scheduled)
                .ToListAsync(ct);

            if (appointmentsToUpdate.Any())
            {
                _logger.LogInformation("Updating {Count} appointments to AwaitingConfirmation.", appointmentsToUpdate.Count);
                foreach (var appt in appointmentsToUpdate)
                {
                    appt.Status = AppointmentStatus.AwaitingConfirmation;
                }

                await context.SaveChangesAsync(ct);
                _logger.LogInformation("Successfully updated appointments.");
            }
            else
            {
                _logger.LogInformation("No appointments found for sweep.");
            }
        }
    }
}
