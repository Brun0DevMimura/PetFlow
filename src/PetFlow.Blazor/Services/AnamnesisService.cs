using System.Net.Http.Json;
using PetFlow.Shared.DTOs.Anamnesis;

namespace PetFlow.Blazor.Services
{
    public interface IAnamnesisService
    {
        Task<List<AnamnesisQuestionDto>> GetQuestionsAsync();
        Task SaveQuestionsAsync(List<AnamnesisQuestionDto> questions);
        Task<List<AnamnesisResponseDto>> GetPatientResponsesAsync(Guid patientId);
        Task SavePatientResponsesAsync(Guid patientId, List<AnamnesisResponseDto> responses);
        Task<string> GenerateTokenAsync(Guid patientId);
        
        // Public
        Task<PublicFormDto> GetPublicFormAsync(string token);
        Task SubmitPublicFormAsync(SubmitAnamnesisDto dto);
    }

    public class AnamnesisService : IAnamnesisService
    {
        private readonly HttpClient _http;

        public AnamnesisService(HttpClient http)
        {
            _http = http;
        }

        public async Task<List<AnamnesisQuestionDto>> GetQuestionsAsync()
        {
            return await _http.GetFromJsonAsync<List<AnamnesisQuestionDto>>("api/anamnesis/questions") ?? new();
        }

        public async Task SaveQuestionsAsync(List<AnamnesisQuestionDto> questions)
        {
            var response = await _http.PostAsJsonAsync("api/anamnesis/questions", questions);
            response.EnsureSuccessStatusCode();
        }

        public async Task<List<AnamnesisResponseDto>> GetPatientResponsesAsync(Guid patientId)
        {
            return await _http.GetFromJsonAsync<List<AnamnesisResponseDto>>($"api/anamnesis/responses/{patientId}") ?? new();
        }

        public async Task SavePatientResponsesAsync(Guid patientId, List<AnamnesisResponseDto> responses)
        {
            var response = await _http.PostAsJsonAsync($"api/anamnesis/responses/{patientId}", responses);
            response.EnsureSuccessStatusCode();
        }

        public async Task<string> GenerateTokenAsync(Guid patientId)
        {
            var response = await _http.PostAsync($"api/anamnesis/generate-token/{patientId}", null);
            return await response.Content.ReadAsStringAsync();
        }

        public async Task<PublicFormDto> GetPublicFormAsync(string token)
        {
            return await _http.GetFromJsonAsync<PublicFormDto>($"api/anamnesis/public/form/{token}") ?? new();
        }

        public async Task SubmitPublicFormAsync(SubmitAnamnesisDto dto)
        {
            var response = await _http.PostAsJsonAsync("api/anamnesis/public/submit", dto);
            response.EnsureSuccessStatusCode();
        }
    }
}
