using PetFlow.Shared.DTOs.External;

namespace PetFlow.Blazor.Services
{
    public interface IBrazilHolidayService
    {
        Task<List<HolidayDto>> GetHolidaysAsync(int year);
    }
}
