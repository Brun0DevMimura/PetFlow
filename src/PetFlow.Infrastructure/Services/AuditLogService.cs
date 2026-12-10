using System;
using System.Text.Json;
using System.Threading.Tasks;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;

namespace PetFlow.Infrastructure.Services
{
    public class AuditLogService : IAuditLogService
    {
        private readonly PetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;

        public AuditLogService(PetFlowDbContext context, ICurrentUserService currentUserService)
        {
            _context = context;
            _currentUserService = currentUserService;
        }

        public async Task LogActionAsync(string action, string entity, string? entityId, string? description = null, object? oldValues = null, object? newValues = null)
        {
            var auditLog = new AuditLog
            {
                TenantId = _currentUserService.TenantId,
                UserId = _currentUserService.UserId,
                UserFullName = _currentUserService.UserFullName,
                Action = action,
                EntityName = entity,
                EntityId = entityId,
                Description = description,
                OldValues = oldValues != null ? JsonSerializer.Serialize(oldValues) : null,
                NewValues = newValues != null ? JsonSerializer.Serialize(newValues) : null,
                Timestamp = DateTime.UtcNow
            };

            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();
        }

        public async Task LogSecurityActionAsync(string action, string? userId = null, string? description = null)
        {
            var auditLog = new AuditLog
            {
                TenantId = _currentUserService.TenantId, // Might be empty for global actions
                UserId = userId ?? _currentUserService.UserId,
                UserFullName = _currentUserService.UserFullName,
                Action = action,
                EntityName = "Security",
                Description = description,
                Timestamp = DateTime.UtcNow
            };

            _context.AuditLogs.Add(auditLog);
            await _context.SaveChangesAsync();
        }
    }
}
