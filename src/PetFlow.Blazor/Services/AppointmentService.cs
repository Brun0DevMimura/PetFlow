using System.Net.Http.Json;
using PetFlow.Shared.DTOs.Appointments;

namespace PetFlow.Blazor.Services
{
    public class AppointmentService : IAppointmentService
    {
        private readonly HttpClient _httpClient;

        public AppointmentService(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public async Task<List<AppointmentDto>> GetAllAsync()
        {
            return await _httpClient.GetFromJsonAsync<List<AppointmentDto>>("api/appointments") ?? new List<AppointmentDto>();
        }

        public async Task<AppointmentDto?> GetByIdAsync(Guid id)
        {
            return await _httpClient.GetFromJsonAsync<AppointmentDto>($"api/appointments/{id}");
        }

        public async Task<List<AppointmentDto>> GetByDateRangeAsync(DateTime start, DateTime end, string? professionalId = null)
        {
            var url = $"api/appointments/date-range?start={start:O}&end={end:O}";
            if (!string.IsNullOrEmpty(professionalId))
            {
                url += $"&professionalId={professionalId}";
            }
            return await _httpClient.GetFromJsonAsync<List<AppointmentDto>>(url) ?? new List<AppointmentDto>();
        }

        public async Task<List<AppointmentDto>> GetByPatientAsync(Guid patientId)
        {
            return await _httpClient.GetFromJsonAsync<List<AppointmentDto>>($"api/appointments/patient/{patientId}") ?? new List<AppointmentDto>();
        }

        public async Task<AppointmentDto> CreateAsync(CreateAppointmentDto dto)
        {
            var response = await _httpClient.PostAsJsonAsync("api/appointments", dto);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<AppointmentDto>() ?? throw new Exception("Failed to create appointment");
        }

        public async Task<AppointmentDto> UpdateAsync(UpdateAppointmentDto dto)
        {
            var response = await _httpClient.PutAsJsonAsync($"api/appointments/{dto.Id}", dto);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<AppointmentDto>() ?? throw new Exception("Failed to update appointment");
        }

        public async Task<bool> DeleteAsync(Guid id, string? deleteScope = null)
        {
            var url = $"api/appointments/{id}";
            if (!string.IsNullOrEmpty(deleteScope))
            {
                url += $"?deleteScope={deleteScope}";
            }
            var response = await _httpClient.DeleteAsync(url);
            return response.IsSuccessStatusCode;
        }

        public async Task SyncGoogleAsync()
        {
            var response = await _httpClient.PostAsync("api/appointments/sync-google", null);
            response.EnsureSuccessStatusCode();
        }

        public async Task<List<AppointmentDto>> GetPendingConfirmationsAsync(DateTime date)
        {
            return await _httpClient.GetFromJsonAsync<List<AppointmentDto>>($"api/appointments/pending-confirmations?date={date:O}") ?? new List<AppointmentDto>();
        }
    }
}
