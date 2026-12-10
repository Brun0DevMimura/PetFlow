using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetFlow.Application.Interfaces;
using PetFlow.Shared.DTOs.Payments;

namespace PetFlow.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class PaymentsController : ControllerBase
    {
        private readonly IPaymentService _paymentService;

        public PaymentsController(IPaymentService paymentService)
        {
            _paymentService = paymentService;
        }

        [HttpGet("patient/{patientId}")]
        public async Task<ActionResult<List<PaymentDto>>> GetPatientPayments(Guid patientId)
        {
            return Ok(await _paymentService.GetPatientPaymentsAsync(patientId));
        }

        [HttpGet("pending")]
        public async Task<ActionResult<List<PaymentDto>>> GetPendingPayments([FromQuery] DateTime? date)
        {
            await _paymentService.GenerateMonthlyPaymentsAsync(); // Ensure payments are generated for current month
            return Ok(await _paymentService.GetPendingPaymentsAsync(date));
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<PaymentDto>> GetById(Guid id)
        {
            var payment = await _paymentService.GetPaymentByIdAsync(id);
            if (payment == null) return NotFound();
            return Ok(payment);
        }

        [HttpPost]
        public async Task<ActionResult<Guid>> Create(CreatePaymentDto dto)
        {
            return Ok(await _paymentService.CreatePaymentAsync(dto));
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePaymentDto dto)
        {
            await _paymentService.UpdatePaymentAsync(id, dto);
            return NoContent();
        }

        [HttpPost("{id}/pay")]
        public async Task<IActionResult> MarkAsPaid(Guid id, [FromQuery] string? paymentMethod, [FromQuery] decimal? amount)
        {
            await _paymentService.MarkAsPaidAsync(id, paymentMethod, amount);
            return NoContent();
        }

        [HttpPatch("{id}/status")]
        public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] string status)
        {
            await _paymentService.UpdatePaymentStatusAsync(id, status);
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            await _paymentService.DeletePaymentAsync(id);
            return NoContent();
        }

        [HttpPost("generate")]
        public async Task<IActionResult> GenerateMonthly()
        {
            await _paymentService.GenerateMonthlyPaymentsAsync();
            return NoContent();
        }
    }
}
