using System.Net.Http.Json;
using PetFlow.Shared.DTOs.Evolutions;

namespace PetFlow.Blazor.Services
{
    public class EvolutionService : IEvolutionService
    {
        private readonly HttpClient _httpClient;

        public EvolutionService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<EvolutionDto>> GetByPatientAsync(Guid patientId)
        {
            return await _httpClient.GetFromJsonAsync<List<EvolutionDto>>($"api/evolutions/patient/{patientId}") ?? new List<EvolutionDto>();
        }

        public async Task<EvolutionDto> CreateAsync(CreateEvolutionDto dto)
        {
            var response = await _httpClient.PostAsJsonAsync("api/evolutions", dto);
            if (!response.IsSuccessStatusCode)
            {
                var errorMsg = await response.Content.ReadAsStringAsync();
                throw new HttpRequestException(string.IsNullOrWhiteSpace(errorMsg) ? $"Erro ({response.StatusCode}) ao criar evolução." : errorMsg);
            }
            // A API retorna o objeto criado
            return await response.Content.ReadFromJsonAsync<EvolutionDto>() 
                ?? throw new InvalidOperationException("A API retornou um objeto nulo ao criar a evolução.");
        }

        public async Task UpdateAsync(Guid id, UpdateEvolutionDto dto)
        {
            var response = await _httpClient.PutAsJsonAsync($"api/evolutions/{id}", dto);
            if (!response.IsSuccessStatusCode)
            {
                var errorMsg = await response.Content.ReadAsStringAsync();
                throw new HttpRequestException(string.IsNullOrWhiteSpace(errorMsg) ? $"Erro ({response.StatusCode}) ao atualizar evolução." : errorMsg);
            }
        }

        public async Task<List<EvolutionDto>> GetByPeriodAsync(DateTime startDate, DateTime endDate)
        {
            var start = startDate.ToString("yyyy-MM-dd");
            var end = endDate.ToString("yyyy-MM-dd");
            return await _httpClient.GetFromJsonAsync<List<EvolutionDto>>($"api/evolutions/report?startDate={start}&endDate={end}") ?? new List<EvolutionDto>();
        }

        public async Task DeleteAsync(Guid id)
        {
            var response = await _httpClient.DeleteAsync($"api/evolutions/{id}");
            response.EnsureSuccessStatusCode();
        }
    }
}
