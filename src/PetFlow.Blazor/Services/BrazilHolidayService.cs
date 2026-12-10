using System.Net.Http.Json;
using PetFlow.Shared.DTOs.External;

namespace PetFlow.Blazor.Services
{
    public class BrazilHolidayService : IBrazilHolidayService
    {
        private readonly HttpClient _httpClient;
        private Dictionary<int, List<HolidayDto>> _cache = new();

        public BrazilHolidayService(HttpClient httpClient)
        {
            _httpClient = httpClient; // Needs a client that can access external internet, or standard client if allowed
        }

        public async Task<List<HolidayDto>> GetHolidaysAsync(int year)
        {
            if (_cache.ContainsKey(year))
            {
                return _cache[year];
            }

            try
            {
                // Using a separate HttpClient instance or named client usually, but for simplicity assuming the default one can reach out 
                // IF CORS is an issue, we might need to proxy through our API.
                // Assuming Client side Blazor can call public API directly.
                var client = new HttpClient(); // Creating new client for external call to avoid base address conflict
                var holidays = await client.GetFromJsonAsync<List<HolidayDto>>($"https://brasilapi.com.br/api/feriados/v1/{year}") ?? new List<HolidayDto>();
                
                _cache[year] = holidays;
                return holidays;
            }
            catch
            {
                return new List<HolidayDto>();
            }
        }
    }
}
