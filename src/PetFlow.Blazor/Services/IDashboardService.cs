using System.Threading.Tasks;
using PetFlow.Shared.DTOs.Dashboard;

namespace PetFlow.Blazor.Services
{
    public interface IDashboardService
    {
        Task<DashboardSummaryDto> GetSummaryAsync(string? professionalId = null);
        Task<DashboardChartsDto> GetChartsAsync(string? professionalId = null);
    }
}
