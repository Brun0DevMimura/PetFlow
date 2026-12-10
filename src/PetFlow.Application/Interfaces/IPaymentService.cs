using PetFlow.Shared.DTOs.Payments;

namespace PetFlow.Application.Interfaces
{
    public interface IPaymentService
    {
        Task<List<PaymentDto>> GetPatientPaymentsAsync(Guid patientId);
        Task<List<PaymentDto>> GetPendingPaymentsAsync(DateTime? date = null);
        Task<PaymentDto?> GetPaymentByIdAsync(Guid id);
        Task<Guid> CreatePaymentAsync(CreatePaymentDto dto);
        Task UpdatePaymentAsync(Guid paymentId, UpdatePaymentDto dto);
        Task MarkAsPaidAsync(Guid paymentId, string? paymentMethod = null, decimal? amount = null);
        Task UpdatePaymentStatusAsync(Guid paymentId, string status);
        Task DeletePaymentAsync(Guid paymentId);
        Task GenerateMonthlyPaymentsAsync();
    }
}
