using PetFlow.Shared.DTOs.Evolutions;

namespace PetFlow.Blazor.Services
{
    public interface IEvolutionService
    {
        Task<List<EvolutionDto>> GetByPatientAsync(Guid patientId);
        Task<EvolutionDto> CreateAsync(CreateEvolutionDto dto);
        Task UpdateAsync(Guid id, UpdateEvolutionDto dto);
        Task<List<EvolutionDto>> GetByPeriodAsync(DateTime startDate, DateTime endDate);
        Task DeleteAsync(Guid id);
    }
}
