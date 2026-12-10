using PetFlow.Shared.DTOs.Schedule;

namespace PetFlow.Blazor.Services
{
    public interface IScheduleService
    {
        Task<List<BlockedDateDto>> GetBlockedDatesAsync(DateTime start, DateTime end);
        Task<Guid> BlockDateAsync(CreateBlockedDateDto dto);
        Task UnblockDateAsync(Guid id);
    }
}
