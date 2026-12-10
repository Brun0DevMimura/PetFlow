using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetFlow.Application.Interfaces;
using PetFlow.Shared.DTOs.Appointments;

namespace PetFlow.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class AppointmentsController : ControllerBase
    {
        private readonly IAppointmentService _appointmentService;

        public AppointmentsController(IAppointmentService appointmentService)
        {
            _appointmentService = appointmentService;
        }

        [HttpGet]
        public async Task<ActionResult<List<AppointmentDto>>> GetAll()
        {
            var appointments = await _appointmentService.GetAllAsync();
            return Ok(appointments);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<AppointmentDto>> GetById(Guid id)
        {
            var appointment = await _appointmentService.GetByIdAsync(id);
            if (appointment == null)
                return NotFound();

            return Ok(appointment);
        }

        [HttpGet("date-range")]
        public async Task<ActionResult<List<AppointmentDto>>> GetByDateRange([FromQuery] DateTime start, [FromQuery] DateTime end, [FromQuery] string? professionalId = null)
        {
            var appointments = await _appointmentService.GetByDateRangeAsync(start, end, professionalId);
            return Ok(appointments);
        }

        [HttpGet("patient/{patientId}")]
        public async Task<ActionResult<List<AppointmentDto>>> GetByPatient(Guid patientId)
        {
            var appointments = await _appointmentService.GetByPatientAsync(patientId);
            return Ok(appointments);
        }

        [HttpPost]
        public async Task<ActionResult<AppointmentDto>> Create([FromBody] CreateAppointmentDto dto)
        {
            var appointment = await _appointmentService.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = appointment.Id }, appointment);
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<AppointmentDto>> Update(Guid id, [FromBody] UpdateAppointmentDto dto)
        {
            if (id != dto.Id)
                return BadRequest("ID mismatch");

            var appointment = await _appointmentService.UpdateAsync(dto);
            return Ok(appointment);
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(Guid id, [FromQuery] string? deleteScope = null)
        {
            var result = await _appointmentService.DeleteAsync(id, deleteScope);
            if (!result)
                return NotFound();

            return NoContent();
        }

        [HttpPost("sync-google")]
        public async Task<ActionResult> SyncGoogle()
        {
            await _appointmentService.SyncExistingAppointmentsWithGoogleAsync();
            return Ok();
        }

        [HttpGet("{id}/recurrence-count")]
        public async Task<ActionResult<int>> GetRecurrenceSeriesCount(Guid id)
        {
            var count = await _appointmentService.GetRecurrenceSeriesCountAsync(id);
            return Ok(count);
        }

        [HttpGet("pending-confirmations")]
        public async Task<ActionResult<List<AppointmentDto>>> GetPendingConfirmations([FromQuery] DateTime date)
        {
            var confirmations = await _appointmentService.GetPendingConfirmationsAsync(date);
            return Ok(confirmations);
        }
    }
}
