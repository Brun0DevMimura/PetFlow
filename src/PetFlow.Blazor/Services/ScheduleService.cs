using System.Net.Http.Json;
using PetFlow.Shared.DTOs.Schedule;

namespace PetFlow.Blazor.Services
{
    public class ScheduleService : IScheduleService
    {
        private readonly HttpClient _httpClient;

        public ScheduleService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<BlockedDateDto>> GetBlockedDatesAsync(DateTime start, DateTime end)
        {
            try 
            {
                // Format dates to ISO 8601
                var startStr = start.ToString("yyyy-MM-ddTHH:mm:ss");
                var endStr = end.ToString("yyyy-MM-ddTHH:mm:ss");
                return await _httpClient.GetFromJsonAsync<List<BlockedDateDto>>($"api/schedule/blocked?start={startStr}&end={endStr}") ?? new List<BlockedDateDto>();
            }
            catch
            {
                return new List<BlockedDateDto>();
            }
        }

        public async Task<Guid> BlockDateAsync(CreateBlockedDateDto dto)
        {
            var response = await _httpClient.PostAsJsonAsync("api/schedule/block", dto);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<Guid>();
        }

        public async Task UnblockDateAsync(Guid id)
        {
            var response = await _httpClient.DeleteAsync($"api/schedule/block/{id}");
            response.EnsureSuccessStatusCode();
        }
    }
}
