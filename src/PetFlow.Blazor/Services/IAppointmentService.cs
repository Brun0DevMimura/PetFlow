using PetFlow.Shared.DTOs.Appointments;

namespace PetFlow.Blazor.Services
{
    public interface IAppointmentService
    {
        Task<List<AppointmentDto>> GetAllAsync();
        Task<AppointmentDto?> GetByIdAsync(Guid id);
        Task<List<AppointmentDto>> GetByDateRangeAsync(DateTime start, DateTime end, string? professionalId = null);
        Task<List<AppointmentDto>> GetByPatientAsync(Guid patientId);
        Task<AppointmentDto> CreateAsync(CreateAppointmentDto dto);
        Task<AppointmentDto> UpdateAsync(UpdateAppointmentDto dto);
        Task<bool> DeleteAsync(Guid id, string? deleteScope = null);
        Task SyncGoogleAsync();
        Task<List<AppointmentDto>> GetPendingConfirmationsAsync(DateTime date);
    }
}
