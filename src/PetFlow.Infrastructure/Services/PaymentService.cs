using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Domain.Enums;
using PetFlow.Shared.DTOs.Payments;
using PetFlow.Shared.Utils;

namespace PetFlow.Infrastructure.Services
{
    public class PaymentService : IPaymentService
    {
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;

        public PaymentService(IPetFlowDbContext context, ICurrentUserService currentUserService)
        {
            _context = context;
            _currentUserService = currentUserService;
        }

        private async Task<string> GetTenantTimeZoneIdAsync()
        {
            if (_currentUserService != null && _currentUserService.TenantId != Guid.Empty)
            {
                var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == _currentUserService.TenantId);
                if (!string.IsNullOrWhiteSpace(tenant?.TimeZoneId))
                {
                    return tenant.TimeZoneId;
                }
            }
            return TimeZoneHelper.DefaultTimeZoneId;
        }

        public async Task<List<PaymentDto>> GetPatientPaymentsAsync(Guid patientId)
        {
            return await _context.Payments
                .Include(p => p.PatientPlan)
                .ThenInclude(pp => pp!.Plan)
                .Where(p => p.PatientId == patientId)
                .OrderByDescending(p => p.DueDate)
                .Select(p => MapToDto(p))
                .ToListAsync();
        }

        public async Task<List<PaymentDto>> GetPendingPaymentsAsync(DateTime? date = null)
        {
            var tz = await GetTenantTimeZoneIdAsync();
            var targetDate = date ?? TimeZoneHelper.GetTodayDate(tz);
            var startOfMonth = new DateTime(targetDate.Year, targetDate.Month, 1);
            var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);

            return await _context.Payments
                .Include(p => p.Patient)
                .Include(p => p.PatientPlan)
                .ThenInclude(pp => pp!.Plan)
                .Where(p => p.DueDate >= startOfMonth && p.DueDate <= endOfMonth)
                .OrderBy(p => p.DueDate)
                .Select(p => MapToDto(p))
                .ToListAsync();
        }

        public async Task<PaymentDto?> GetPaymentByIdAsync(Guid id)
        {
            var payment = await _context.Payments
                .Include(p => p.Patient)
                .Include(p => p.PatientPlan)
                .ThenInclude(pp => pp!.Plan)
                .FirstOrDefaultAsync(p => p.Id == id);

            return payment != null ? MapToDto(payment) : null;
        }

        public async Task<Guid> CreatePaymentAsync(CreatePaymentDto dto)
        {
            var category = Enum.TryParse<PaymentCategory>(dto.Category, true, out var parsedCat)
                ? parsedCat
                : PaymentCategory.Plan;
            var status = Enum.TryParse<PaymentStatus>(dto.Status, true, out var parsedStatus)
                ? parsedStatus
                : PaymentStatus.Pending;

            var payment = new Payment
            {
                Id = Guid.NewGuid(),
                PatientId = dto.PatientId,
                PatientPlanId = dto.PatientPlanId,
                ProductId = dto.ProductId,
                Quantity = Math.Max(1, dto.Quantity),
                Category = category,
                Description = dto.Description,
                Amount = dto.Amount,
                DueDate = dto.DueDate,
                Status = status,
                PaidAt = status == PaymentStatus.Paid ? DateTime.UtcNow : null,
                PaymentMethod = dto.PaymentMethod,
                Notes = dto.Notes,
                TenantId = _currentUserService.TenantId
            };

            _context.Payments.Add(payment);
            await _context.SaveChangesAsync();

            return payment.Id;
        }

        public async Task MarkAsPaidAsync(Guid paymentId, string? paymentMethod = null, decimal? amount = null)
        {
            var payment = await _context.Payments.FirstOrDefaultAsync(p => p.Id == paymentId);
            if (payment == null) throw new Exception("Pagamento não encontrado");
 
            payment.Status = PaymentStatus.Paid;
            payment.PaidAt = DateTime.UtcNow;
            payment.PaymentMethod = paymentMethod;
            
            if (amount.HasValue)
            {
                payment.Amount = amount.Value;
            }
 
            await _context.SaveChangesAsync();
        }

        public async Task UpdatePaymentAsync(Guid paymentId, UpdatePaymentDto dto)
        {
            var payment = await _context.Payments.FirstOrDefaultAsync(p => p.Id == paymentId);
            if (payment == null) throw new Exception("Pagamento não encontrado");

            payment.Amount = dto.Amount;
            payment.DueDate = dto.DueDate;
            payment.PaymentMethod = dto.PaymentMethod;
            payment.Notes = dto.Notes;

            if (Enum.TryParse<PaymentStatus>(dto.Status, true, out var status))
            {
                payment.Status = status;
                if (status == PaymentStatus.Paid)
                {
                    payment.PaidAt = dto.PaidAt ?? DateTime.UtcNow;
                }
                else
                {
                    payment.PaidAt = null;
                }
            }
            else if (dto.PaidAt.HasValue)
            {
                payment.PaidAt = dto.PaidAt;
                payment.Status = PaymentStatus.Paid;
            }

            await _context.SaveChangesAsync();
        }

        public async Task UpdatePaymentStatusAsync(Guid paymentId, string status)
        {
            var payment = await _context.Payments.FirstOrDefaultAsync(p => p.Id == paymentId);
            if (payment == null) throw new Exception("Pagamento não encontrado");

            payment.Status = Enum.Parse<PaymentStatus>(status);
            if (payment.Status == PaymentStatus.Paid && payment.PaidAt == null)
            {
                payment.PaidAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
        }

        public async Task DeletePaymentAsync(Guid paymentId)
        {
            var payment = await _context.Payments.FirstOrDefaultAsync(p => p.Id == paymentId);
            if (payment == null) throw new Exception("Pagamento não encontrado");

            _context.Payments.Remove(payment);
            await _context.SaveChangesAsync();
        }

        public async Task GenerateMonthlyPaymentsAsync()
        {
            var tz = await GetTenantTimeZoneIdAsync();
            var today = TimeZoneHelper.GetTodayDate(tz);
            var startOfMonth = new DateTime(today.Year, today.Month, 1);
            var endOfMonth = startOfMonth.AddMonths(1).AddDays(-1);

            // Fetch all active monthly patient plans for this tenant
            var activePlans = await _context.PatientPlans
                .Include(pp => pp.Plan)
                .Where(pp => pp.Active && pp.PaymentDay.HasValue && pp.Plan!.Type == PlanType.Monthly)
                .ToListAsync();

            foreach (var plan in activePlans)
            {
                // Check if payment already exists for this month
                var exists = await _context.Payments
                    .AnyAsync(p => p.PatientPlanId == plan.Id && 
                                 p.DueDate >= startOfMonth && 
                                 p.DueDate <= endOfMonth);

                if (!exists)
                {
                    var safeDay = Math.Clamp(plan.PaymentDay!.Value, 1, DateTime.DaysInMonth(today.Year, today.Month));
                    var dueDate = new DateTime(today.Year, today.Month, safeDay);
                    
                    var payment = new Payment
                    {
                        Id = Guid.NewGuid(),
                        PatientId = plan.PatientId,
                        PatientPlanId = plan.Id,
                        Amount = plan.Price,
                        DueDate = dueDate,
                        Status = dueDate < today ? PaymentStatus.Overdue : PaymentStatus.Pending,
                        TenantId = plan.TenantId // Ensure correct tenant
                    };

                    _context.Payments.Add(payment);
                }
            }

            await _context.SaveChangesAsync();
        }

        private static PaymentDto MapToDto(Payment p) => new()
        {
            Id = p.Id,
            PatientId = p.PatientId,
            PatientName = p.Patient?.FullName ?? "Paciente",
            PatientPhone = p.Patient?.Phone ?? "",
            PatientPlanId = p.PatientPlanId,
            PlanName = !string.IsNullOrWhiteSpace(p.Description)
                ? p.Description
                : (p.PatientPlan?.Plan?.Name ?? (p.Category == PaymentCategory.Product ? "Produto" : p.Category == PaymentCategory.SingleService ? "Serviço Avulso" : "Plano")),
            Amount = p.Amount,
            DueDate = p.DueDate,
            PaidAt = p.PaidAt,
            Status = p.Status.ToString(),
            Category = p.Category.ToString(),
            ProductId = p.ProductId,
            Quantity = p.Quantity,
            Description = p.Description,
            PaymentMethod = p.PaymentMethod,
            Notes = p.Notes
        };
    }
}
