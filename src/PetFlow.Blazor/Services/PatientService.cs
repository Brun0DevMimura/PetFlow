using System.Net.Http.Json;
using System.Text.Json;
using PetFlow.Shared.DTOs.Patients;

namespace PetFlow.Blazor.Services
{
    public class PatientService : IPatientService
    {
        private readonly HttpClient _httpClient;

        public PatientService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<PatientDto>> GetAllAsync()
        {
            return await _httpClient.GetFromJsonAsync<List<PatientDto>>("api/patients") ?? new List<PatientDto>();
        }

        public async Task<PatientDto?> GetByIdAsync(Guid id)
        {
            return await _httpClient.GetFromJsonAsync<PatientDto>($"api/patients/{id}");
        }

        public async Task<Guid> CreateAsync(CreatePatientDto dto)
        {
            var response = await _httpClient.PostAsJsonAsync("api/patients", dto);
            if (!response.IsSuccessStatusCode)
            {
                var errorMessage = await ExtractErrorMessageAsync(response);
                throw new Exception(errorMessage);
            }
            return await response.Content.ReadFromJsonAsync<Guid>();
        }

        public async Task UpdateAsync(Guid id, UpdatePatientDto dto)
        {
            var response = await _httpClient.PutAsJsonAsync($"api/patients/{id}", dto);
            if (!response.IsSuccessStatusCode)
            {
                var errorMessage = await ExtractErrorMessageAsync(response);
                throw new Exception(errorMessage);
            }
        }

        public async Task DeleteAsync(Guid id)
        {
            var response = await _httpClient.DeleteAsync($"api/patients/{id}");
            if (!response.IsSuccessStatusCode)
            {
                var errorMessage = await ExtractErrorMessageAsync(response);
                throw new Exception(errorMessage);
            }
        }

        public async Task RestoreAsync(Guid id)
        {
            var response = await _httpClient.PostAsync($"api/patients/{id}/restore", null);
            if (!response.IsSuccessStatusCode)
            {
                var errorMessage = await ExtractErrorMessageAsync(response);
                throw new Exception(errorMessage);
            }
        }

        public async Task<ImportPatientsResult> ImportPatientsAsync(List<CreatePatientDto> patients)
        {
            var response = await _httpClient.PostAsJsonAsync("api/patients/import", patients);
            if (!response.IsSuccessStatusCode)
            {
                var errorMessage = await ExtractErrorMessageAsync(response);
                throw new Exception(errorMessage);
            }
            return await response.Content.ReadFromJsonAsync<ImportPatientsResult>() ?? new ImportPatientsResult();
        }

        private static async Task<string> ExtractErrorMessageAsync(HttpResponseMessage response)
        {
            try
            {
                var content = await response.Content.ReadAsStringAsync();
                Console.WriteLine($"[API Error Detail] Status {response.StatusCode}: {content}");
                
                if (!string.IsNullOrWhiteSpace(content))
                {
                    try
                    {
                        var errorObj = JsonSerializer.Deserialize<JsonElement>(content);
                        if (errorObj.TryGetProperty("error", out var errorProp))
                        {
                            return errorProp.GetString() ?? content;
                        }
                    }
                    catch
                    {
                        return content;
                    }
                }
            }
            catch { }
            return $"Erro ao processar a requisição ({(int)response.StatusCode})";
        }
    }
}
