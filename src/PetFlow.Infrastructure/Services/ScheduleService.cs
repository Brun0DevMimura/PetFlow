using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Schedule;

namespace PetFlow.Infrastructure.Services
{
    public class ScheduleService : IScheduleService
    {
        private readonly IPetFlowDbContext _context;

        public ScheduleService(IPetFlowDbContext context)
        {
            _context = context;
        }

        public async Task<Guid> BlockDateAsync(CreateBlockedDateDto dto, CancellationToken ct = default)
        {
            var blockedDate = new BlockedDate
            {
                Start = dto.Start,
                End = dto.End,
                Description = dto.Description,
                CreatedAt = DateTime.UtcNow
            };

            _context.BlockedDates.Add(blockedDate);
            await _context.SaveChangesAsync(ct);

            return blockedDate.Id;
        }

        public async Task DeleteBlockedDateAsync(Guid id, CancellationToken ct = default)
        {
            var blockedDate = await _context.BlockedDates.FindAsync(new object[] { id }, ct);

            if (blockedDate == null)
                throw new KeyNotFoundException($"BlockedDate with ID {id} not found.");

            _context.BlockedDates.Remove(blockedDate);
            await _context.SaveChangesAsync(ct);
        }

        public async Task<List<BlockedDateDto>> GetBlockedDatesAsync(DateTime start, DateTime end, CancellationToken ct = default)
        {
            return await _context.BlockedDates
                .Where(b => b.Start < end && b.End > start)
                .Select(b => new BlockedDateDto
                {
                    Id = b.Id,
                    Start = b.Start,
                    End = b.End,
                    Description = b.Description
                })
                .ToListAsync(ct);
        }
    }
}
