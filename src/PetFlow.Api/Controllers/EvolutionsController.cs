using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetFlow.Application.Interfaces;
using PetFlow.Shared.DTOs.Evolutions;

namespace PetFlow.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class EvolutionsController : ControllerBase
    {
        private readonly IEvolutionService _evolutionService;

        public EvolutionsController(IEvolutionService evolutionService)
        {
            _evolutionService = evolutionService;
        }

        [HttpGet("patient/{patientId}")]
        public async Task<ActionResult<List<EvolutionDto>>> GetByPatient(Guid patientId)
        {
            var evolutions = await _evolutionService.GetByPatientAsync(patientId);
            return Ok(evolutions);
        }

        [HttpPost]
        [Authorize(Roles = "SuperAdmin,Admin,Professional,Profissional")]
        public async Task<ActionResult<EvolutionDto>> Create(CreateEvolutionDto dto)
        {
            var resultDto = await _evolutionService.CreateAsync(dto);
            return CreatedAtAction(nameof(GetByPatient), new { patientId = resultDto.PatientId }, resultDto);
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "SuperAdmin,Admin,Professional,Profissional")]
        public async Task<IActionResult> Update(Guid id, UpdateEvolutionDto dto)
        {
            await _evolutionService.UpdateAsync(id, dto);
            return NoContent();
        }

        [HttpGet("report")]
        public async Task<ActionResult<List<EvolutionDto>>> GetByPeriod([FromQuery] DateTime startDate, [FromQuery] DateTime endDate)
        {
            var evolutions = await _evolutionService.GetByPeriodAsync(startDate, endDate);
            return Ok(evolutions);
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "SuperAdmin,Admin,Professional,Profissional")]
        public async Task<IActionResult> Delete(Guid id)
        {
            await _evolutionService.DeleteAsync(id);
            return NoContent();
        }
    }
}
