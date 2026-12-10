using System.Threading.Tasks;

namespace PetFlow.Application.Interfaces
{
    public interface IAuditLogService
    {
        Task LogActionAsync(string action, string entity, string? entityId, string? description = null, object? oldValues = null, object? newValues = null);
        Task LogSecurityActionAsync(string action, string? userId = null, string? description = null);
    }
}
