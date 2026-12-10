using PetFlow.Shared.DTOs.Patients;

namespace PetFlow.Application.Interfaces
{
    public interface IPatientService
    {
        Task<Guid> CreatePatientAsync(CreatePatientDto dto, CancellationToken ct = default);
        Task UpdatePatientAsync(UpdatePatientDto dto, CancellationToken ct = default);
        Task DeletePatientAsync(Guid id, CancellationToken ct = default);
        Task RestorePatientAsync(Guid id, CancellationToken ct = default);
        Task<List<PatientDto>> GetPatientsAsync(CancellationToken ct = default);
        Task<PatientDto?> GetPatientByIdAsync(Guid id, CancellationToken ct = default);
        Task<ImportPatientsResult> ImportPatientsAsync(List<CreatePatientDto> patients, CancellationToken ct = default);
    }
}
