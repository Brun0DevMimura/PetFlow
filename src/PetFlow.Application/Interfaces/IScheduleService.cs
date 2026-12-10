using PetFlow.Shared.DTOs.Schedule;

namespace PetFlow.Application.Interfaces
{
    public interface IScheduleService
    {
        Task<Guid> BlockDateAsync(CreateBlockedDateDto dto, CancellationToken ct = default);
        Task DeleteBlockedDateAsync(Guid id, CancellationToken ct = default);
        Task<List<BlockedDateDto>> GetBlockedDatesAsync(DateTime start, DateTime end, CancellationToken ct = default);
    }
}
