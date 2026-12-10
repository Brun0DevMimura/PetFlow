using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetFlow.Application.Interfaces;
using PetFlow.Shared.DTOs.Integrations;
using System.Security.Claims;

namespace PetFlow.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class IntegrationsController : ControllerBase
    {
        private readonly IGoogleCalendarService _calendarService;

        public IntegrationsController(IGoogleCalendarService calendarService)
        {
            _calendarService = calendarService;
        }

        [HttpGet("google/auth-url")]
        public IActionResult GetGoogleAuthUrl([FromQuery] string redirectUri)
        {
            try
            {
                var url = _calendarService.GetAuthUrl(redirectUri);
                return Ok(new { Url = url });
            }
            catch (Exception ex)
            {
                return BadRequest("Configuration error: " + ex.Message);
            }
        }

        [HttpPost("google/callback")]
        public async Task<ActionResult<IntegrationStatusDto>> GoogleCallback([FromBody] ConnectGoogleCalendarDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();

            var result = await _calendarService.ExchangeCodeForTokenAsync(userId, dto.Code, dto.RedirectUri);
            return Ok(result);
        }

        [HttpGet("status")]
        public async Task<ActionResult<IntegrationStatusDto>> GetStatus()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();

            var result = await _calendarService.GetStatusAsync(userId);
            return Ok(result);
        }
        
        [HttpPost("google/disconnect")]
        public async Task<IActionResult> DisconnectGoogle()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();

            await _calendarService.DisconnectAsync(userId);
            return NoContent();
        }

        [HttpGet("google/calendars")]
        public async Task<ActionResult<List<GoogleCalendarListEntryDto>>> ListCalendars()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();

            var result = await _calendarService.ListCalendarsAsync(userId);
            return Ok(result);
        }

        [HttpPost("google/calendars/settings")]
        public async Task<IActionResult> UpdateCalendarSettings([FromBody] UpdateCalendarSettingsDto dto)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (userId == null) return Unauthorized();

            await _calendarService.UpdateCalendarSettingsAsync(userId, dto);
            return NoContent();
        }
    }
}
