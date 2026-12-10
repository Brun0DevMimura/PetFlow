using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetFlow.Application.Interfaces;
using PetFlow.Shared.DTOs.Schedule;

namespace PetFlow.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class ScheduleController : ControllerBase
    {
        private readonly IScheduleService _scheduleService;

        public ScheduleController(IScheduleService scheduleService)
        {
            _scheduleService = scheduleService;
        }

        [HttpGet("blocked")]
        public async Task<ActionResult<List<BlockedDateDto>>> GetBlockedDates([FromQuery] DateTime start, [FromQuery] DateTime end)
        {
            var result = await _scheduleService.GetBlockedDatesAsync(start, end);
            return Ok(result);
        }

        [HttpPost("block")]
        public async Task<ActionResult<Guid>> BlockDate([FromBody] CreateBlockedDateDto dto)
        {
            var id = await _scheduleService.BlockDateAsync(dto);
            return Ok(id);
        }

        [HttpDelete("block/{id}")]
        public async Task<IActionResult> UnblockDate(Guid id)
        {
            await _scheduleService.DeleteBlockedDateAsync(id);
            return NoContent();
        }
    }
}
