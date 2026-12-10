using System.Net.Http.Json;
using PetFlow.Shared.DTOs.Payments;

namespace PetFlow.Blazor.Services
{
    public interface IPaymentService
    {
        Task<List<PaymentDto>> GetPatientPaymentsAsync(Guid patientId);
        Task<List<PaymentDto>> GetPendingPaymentsAsync(DateTime? date = null);
        Task<PaymentDto?> GetByIdAsync(Guid id);
        Task<Guid> CreatePaymentAsync(CreatePaymentDto dto);
        Task UpdatePaymentAsync(Guid paymentId, UpdatePaymentDto dto);
        Task MarkAsPaidAsync(Guid paymentId, string? paymentMethod = null, decimal? amount = null);
        Task UpdatePaymentStatusAsync(Guid paymentId, string status);
        Task DeletePaymentAsync(Guid paymentId);
        Task GenerateMonthlyPaymentsAsync();
    }

    public class PaymentService : IPaymentService
    {
        private readonly HttpClient _http;

        public PaymentService(HttpClient http)
        {
            _http = http;
        }

        public async Task<List<PaymentDto>> GetPatientPaymentsAsync(Guid patientId)
        {
            return await _http.GetFromJsonAsync<List<PaymentDto>>($"api/payments/patient/{patientId}") ?? new();
        }

        public async Task<List<PaymentDto>> GetPendingPaymentsAsync(DateTime? date = null)
        {
            var url = "api/payments/pending";
            if (date.HasValue) url += $"?date={date.Value:yyyy-MM-dd}";
            return await _http.GetFromJsonAsync<List<PaymentDto>>(url) ?? new();
        }

        public async Task<PaymentDto?> GetByIdAsync(Guid id)
        {
            return await _http.GetFromJsonAsync<PaymentDto>($"api/payments/{id}");
        }

        public async Task<Guid> CreatePaymentAsync(CreatePaymentDto dto)
        {
            var response = await _http.PostAsJsonAsync("api/payments", dto);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<Guid>();
        }

        public async Task UpdatePaymentAsync(Guid paymentId, UpdatePaymentDto dto)
        {
            var response = await _http.PutAsJsonAsync($"api/payments/{paymentId}", dto);
            response.EnsureSuccessStatusCode();
        }

        public async Task MarkAsPaidAsync(Guid paymentId, string? paymentMethod = null, decimal? amount = null)
        {
            var url = $"api/payments/{paymentId}/pay";
            var queryParams = new List<string>();
            if (!string.IsNullOrEmpty(paymentMethod)) queryParams.Add($"paymentMethod={Uri.EscapeDataString(paymentMethod)}");
            if (amount.HasValue) queryParams.Add($"amount={amount.Value.ToString(System.Globalization.CultureInfo.InvariantCulture)}");
            
            if (queryParams.Any()) url += "?" + string.Join("&", queryParams);
            
            var response = await _http.PostAsync(url, null);
            response.EnsureSuccessStatusCode();
        }

        public async Task UpdatePaymentStatusAsync(Guid paymentId, string status)
        {
            var response = await _http.PatchAsJsonAsync($"api/payments/{paymentId}/status", status);
            response.EnsureSuccessStatusCode();
        }

        public async Task DeletePaymentAsync(Guid paymentId)
        {
            var response = await _http.DeleteAsync($"api/payments/{paymentId}");
            response.EnsureSuccessStatusCode();
        }

        public async Task GenerateMonthlyPaymentsAsync()
        {
            var response = await _http.PostAsync("api/payments/generate", null);
            response.EnsureSuccessStatusCode();
        }
    }
}
