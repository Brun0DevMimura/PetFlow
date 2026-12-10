using PetFlow.Shared.DTOs.Patients;

namespace PetFlow.Blazor.Services
{
    public interface IPatientService
    {
        Task<List<PatientDto>> GetAllAsync();
        Task<PatientDto?> GetByIdAsync(Guid id);
        Task<Guid> CreateAsync(CreatePatientDto dto);
        Task UpdateAsync(Guid id, UpdatePatientDto dto);
        Task DeleteAsync(Guid id);
        Task RestoreAsync(Guid id);
        Task<ImportPatientsResult> ImportPatientsAsync(List<CreatePatientDto> patients);
    }
}
