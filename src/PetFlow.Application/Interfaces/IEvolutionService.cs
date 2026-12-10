using PetFlow.Shared.DTOs.Evolutions;

namespace PetFlow.Application.Interfaces
{
    public interface IEvolutionService
    {
        Task<List<EvolutionDto>> GetByPatientAsync(Guid patientId, CancellationToken ct = default);
        Task<EvolutionDto> CreateAsync(CreateEvolutionDto dto, CancellationToken ct = default);
        Task UpdateAsync(Guid id, UpdateEvolutionDto dto, CancellationToken ct = default);
        Task<List<EvolutionDto>> GetByPeriodAsync(DateTime startDate, DateTime endDate, CancellationToken ct = default);
        Task DeleteAsync(Guid id, CancellationToken ct = default);
    }
}
