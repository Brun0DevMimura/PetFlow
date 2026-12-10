using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetFlow.Application.Interfaces;
using PetFlow.Shared.DTOs.Plans;

namespace PetFlow.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class PlansController : ControllerBase
    {
        private readonly IPlanService _planService;

        public PlansController(IPlanService planService)
        {
            _planService = planService;
        }

        [HttpGet]
        public async Task<ActionResult<List<PlanDto>>> GetAll([FromQuery] bool includeInactive = false)
        {
            return Ok(await _planService.GetAllAsync(includeInactive));
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<PlanDto>> GetById(Guid id)
        {
            var plan = await _planService.GetByIdAsync(id);
            if (plan == null) return NotFound("Plano não encontrado.");
            return Ok(plan);
        }

        [HttpPost]
        [Authorize(Roles = "SuperAdmin,Admin,Secretary,Professional,Profissional")]
        public async Task<ActionResult<Guid>> Create(CreatePlanDto dto)
        {
            var createdId = await _planService.CreateAsync(dto);
            return CreatedAtAction(nameof(GetById), new { id = createdId }, createdId);
        }

        [HttpPut("{id}")]
        [Authorize(Roles = "SuperAdmin,Admin,Secretary,Professional,Profissional")]
        public async Task<IActionResult> Update(Guid id, UpdatePlanDto dto)
        {
            if (id != dto.Id) return BadRequest("O identificador do plano não confere.");
            try
            {
                await _planService.UpdateAsync(dto);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPatch("{id}/toggle")]
        [Authorize(Roles = "SuperAdmin,Admin,Secretary,Professional,Profissional")]
        public async Task<IActionResult> ToggleStatus(Guid id)
        {
            try
            {
                await _planService.ToggleStatusAsync(id);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpDelete("{id}")]
        [Authorize(Roles = "SuperAdmin,Admin,Secretary,Professional,Profissional")]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                await _planService.DeleteAsync(id);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // Patient Plans endpoints
        [HttpGet("patient/{patientId}")]
        public async Task<ActionResult<List<PatientPlanDto>>> GetPatientPlans(Guid patientId)
        {
            return Ok(await _planService.GetPatientPlansAsync(patientId));
        }

        [HttpPost("patient")]
        public async Task<ActionResult<Guid>> AddPatientPlan(CreatePatientPlanDto dto)
        {
            var createdId = await _planService.AddPatientPlanAsync(dto);
            return Ok(createdId);
        }

        [HttpDelete("patient/{patientPlanId}")]
        [Authorize(Roles = "SuperAdmin,Admin,Secretary,Professional,Profissional")]
        public async Task<IActionResult> RemovePatientPlan(Guid patientPlanId)
        {
            try
            {
                await _planService.RemovePatientPlanAsync(patientPlanId);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPatch("patient/{patientPlanId}/toggle")]
        [Authorize(Roles = "SuperAdmin,Admin,Secretary,Professional,Profissional")]
        public async Task<IActionResult> TogglePatientPlanStatus(Guid patientPlanId)
        {
            try
            {
                await _planService.TogglePatientPlanStatusAsync(patientPlanId);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPut("patient/{patientPlanId}")]
        [Authorize(Roles = "SuperAdmin,Admin,Secretary,Professional,Profissional")]
        public async Task<IActionResult> UpdatePatientPlan(Guid patientPlanId, UpdatePatientPlanDto dto)
        {
            if (patientPlanId != dto.Id) return BadRequest();
            try
            {
                await _planService.UpdatePatientPlanAsync(dto);
                return NoContent();
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpPost("patient/renew")]
        [Authorize(Roles = "SuperAdmin,Admin,Secretary,Professional,Profissional")]
        public async Task<IActionResult> RenewPatientPlan(RenewPatientPlanDto dto)
        {
            try
            {
                var newId = await _planService.RenewPatientPlanAsync(dto);
                return Ok(newId);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        [HttpGet("patient/{patientId}/retroactive-sessions")]
        [Authorize(Roles = "SuperAdmin,Admin,Secretary,Professional,Profissional")]
        public async Task<IActionResult> CheckRetroactiveSessions(Guid patientId, [FromQuery] DateTime startDate, [FromQuery] DateTime? endDate)
        {
            try
            {
                var result = await _planService.CheckRetroactiveSessionsAsync(patientId, startDate, endDate);
                return Ok(result);
            }
            catch (Exception ex)
            {
                return BadRequest(ex.Message);
            }
        }

        // FIN-05: Alunos vinculados, propagação de reajuste e migração em massa
        [HttpGet("{id}/students")]
        public async Task<ActionResult<List<PlanStudentLinkDto>>> GetPlanStudents(Guid id)
        {
            return Ok(await _planService.GetPlanStudentsAsync(id));
        }

        [HttpPost("{id}/propagate-adjustment")]
        [Authorize(Roles = "SuperAdmin,Admin,Secretary,Professional,Profissional")]
        public async Task<IActionResult> PropagateAdjustment(Guid id, [FromBody] PropagatePlanAdjustmentRequest request)
        {
            try
            {
                var affected = await _planService.PropagatePlanAdjustmentAsync(id, request);
                return Ok(new { affectedCount = affected, message = $"Reajuste propagado para {affected} aluno(s) ativo(s)." });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
        }

        [HttpPost("bulk-migrate")]
        [Authorize(Roles = "SuperAdmin,Admin,Secretary,Professional,Profissional")]
        public async Task<IActionResult> BulkMigrate([FromBody] BulkMigratePlanRequest request)
        {
            try
            {
                var migrated = await _planService.BulkMigratePlanAsync(request);
                return Ok(new { migratedCount = migrated, message = $"{migrated} aluno(s) migrado(s) com sucesso." });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(ex.Message);
            }
        }
    }
}
