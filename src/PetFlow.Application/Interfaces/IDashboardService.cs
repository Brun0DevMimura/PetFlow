using System.Threading;
using System.Threading.Tasks;
using PetFlow.Shared.DTOs.Dashboard;

namespace PetFlow.Application.Interfaces
{
    public interface IDashboardService
    {
        Task<DashboardSummaryDto> GetSummaryAsync(string? professionalId = null, bool includeFinance = true, CancellationToken ct = default);
    }
}
