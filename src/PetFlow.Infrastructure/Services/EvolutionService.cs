using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Evolutions;

namespace PetFlow.Infrastructure.Services
{
    public class EvolutionService : IEvolutionService
    {
        private readonly IPetFlowDbContext _context;

        private readonly IAuditLogService _auditLogService;

        public EvolutionService(IPetFlowDbContext context, IAuditLogService auditLogService)
        {
            _context = context;
            _auditLogService = auditLogService;
        }

        public async Task<List<EvolutionDto>> GetByPatientAsync(Guid patientId, CancellationToken ct = default)
        {
            return await _context.Evolutions
                .Where(e => e.PatientId == patientId)
                .OrderByDescending(e => e.Date)
                .Select(e => new EvolutionDto
                {
                    Id = e.Id,
                    PatientId = e.PatientId,
                    Date = e.Date,
                    Content = e.Content,
                    CreatedAt = e.CreatedAt
                })
                .ToListAsync(ct);
        }

        public async Task<EvolutionDto> CreateAsync(CreateEvolutionDto dto, CancellationToken ct = default)
        {
            var patientExists = await _context.Patients.AnyAsync(p => p.Id == dto.PatientId, ct);
            if (!patientExists)
                throw new KeyNotFoundException("Patient not found");

            var evolution = new Evolution
            {
                PatientId = dto.PatientId,
                Date = dto.Date,
                Content = dto.Content,
                CreatedAt = DateTime.UtcNow
            };

            _context.Evolutions.Add(evolution);
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Create", "Evolution", evolution.Id.ToString(), $"Histórico/Evolução criada para o paciente {dto.PatientId}.", null, evolution);

            return new EvolutionDto
            {
                Id = evolution.Id,
                PatientId = evolution.PatientId,
                Date = evolution.Date,
                Content = evolution.Content,
                CreatedAt = evolution.CreatedAt
            };
        }

        public async Task UpdateAsync(Guid id, UpdateEvolutionDto dto, CancellationToken ct = default)
        {
            if (id != dto.Id)
                throw new ArgumentException("ID mismatch");

            var evolution = await _context.Evolutions.FindAsync(new object[] { id }, ct);
            if (evolution == null)
                throw new KeyNotFoundException("Evolution not found");

            var oldValues = new { evolution.Date, evolution.Content };
            evolution.Date = dto.Date;
            evolution.Content = dto.Content;

            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Update", "Evolution", id.ToString(), $"Histórico/Evolução {id} atualizada.", oldValues, evolution);
        }

        public async Task<List<EvolutionDto>> GetByPeriodAsync(DateTime startDate, DateTime endDate, CancellationToken ct = default)
        {
            return await _context.Evolutions
                .Include(e => e.Patient)
                .Where(e => e.Date.Date >= startDate.Date && e.Date.Date <= endDate.Date)
                .OrderBy(e => e.Patient!.FullName)
                .ThenBy(e => e.Date)
                .Select(e => new EvolutionDto
                {
                    Id = e.Id,
                    PatientId = e.PatientId,
                    PatientName = e.Patient!.FullName,
                    Date = e.Date,
                    Content = e.Content,
                    CreatedAt = e.CreatedAt
                })
                .ToListAsync(ct);
        }

        public async Task DeleteAsync(Guid id, CancellationToken ct = default)
        {
            var evolution = await _context.Evolutions.FindAsync(new object[] { id }, ct);
            if (evolution == null)
                throw new KeyNotFoundException("Evolution not found");

            var description = $"Histórico/Evolução {id} excluída.";
            _context.Evolutions.Remove(evolution);
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync("Delete", "Evolution", id.ToString(), description, evolution, null);
        }
    }
}
