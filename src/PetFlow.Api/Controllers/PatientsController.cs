using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetFlow.Application.Interfaces;
using PetFlow.Shared.DTOs.Patients;

namespace PetFlow.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class PatientsController : ControllerBase
    {
        private readonly IPatientService _patientService;

        public PatientsController(IPatientService patientService)
        {
            _patientService = patientService;
        }

        [HttpGet]
        public async Task<ActionResult<List<PatientDto>>> GetAll()
        {
            var patients = await _patientService.GetPatientsAsync();
            return Ok(patients);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<PatientDto>> GetById(Guid id)
        {
            var patient = await _patientService.GetPatientByIdAsync(id);
            if (patient == null) return NotFound();
            return Ok(patient);
        }

        [HttpPost]
        public async Task<ActionResult<Guid>> Create([FromBody] CreatePatientDto dto)
        {
            try
            {
                var id = await _patientService.CreatePatientAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id }, id);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[PatientsController.Create] Error: {ex}");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] UpdatePatientDto dto)
        {
            try
            {
                if (id != dto.Id) return BadRequest();
                await _patientService.UpdatePatientAsync(dto);
                return NoContent();
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { error = ex.Message });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[PatientsController.Update] Error: {ex}");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                await _patientService.DeletePatientAsync(id);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[PatientsController.Delete] Error: {ex}");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("{id}/restore")]
        public async Task<IActionResult> Restore(Guid id)
        {
            try
            {
                await _patientService.RestorePatientAsync(id);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { error = ex.Message });
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[PatientsController.Restore] Error: {ex}");
                return StatusCode(500, new { error = ex.Message });
            }
        }

        [HttpPost("import")]
        public async Task<ActionResult<ImportPatientsResult>> Import([FromBody] List<CreatePatientDto> patients)
        {
            try
            {
                var result = await _patientService.ImportPatientsAsync(patients);
                return Ok(result);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine($"[PatientsController.Import] Error: {ex}");
                return StatusCode(500, new { error = ex.Message });
            }
        }
    }
}
