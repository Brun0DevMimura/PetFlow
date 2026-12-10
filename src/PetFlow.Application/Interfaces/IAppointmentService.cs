using PetFlow.Shared.DTOs.Appointments;

namespace PetFlow.Application.Interfaces
{
    public interface IAppointmentService
    {
        Task<AppointmentDto> CreateAsync(CreateAppointmentDto dto, CancellationToken ct = default);
        Task<AppointmentDto> UpdateAsync(UpdateAppointmentDto dto, CancellationToken ct = default);
        Task<bool> DeleteAsync(Guid id, string? deleteScope = null, CancellationToken ct = default);
        Task<List<AppointmentDto>> GetAllAsync(CancellationToken ct = default);
        Task<AppointmentDto?> GetByIdAsync(Guid id, CancellationToken ct = default);
        Task<List<AppointmentDto>> GetByDateRangeAsync(DateTime start, DateTime end, string? professionalId = null, CancellationToken ct = default);
        Task<List<AppointmentDto>> GetByPatientAsync(Guid patientId, CancellationToken ct = default);
        Task SyncExistingAppointmentsWithGoogleAsync(CancellationToken ct = default);
        Task<int> GetRecurrenceSeriesCountAsync(Guid appointmentId, CancellationToken ct = default);
        Task<List<AppointmentDto>> GetPendingConfirmationsAsync(DateTime targetDate, CancellationToken ct = default);
    }
}
