using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;

namespace PetFlow.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class NotificationsController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;

        public NotificationsController(IPetFlowDbContext context, ICurrentUserService currentUserService)
        {
            _context = context;
            _currentUserService = currentUserService;
        }

        [HttpGet("active")]
        public async Task<ActionResult<IEnumerable<SystemNotification>>> GetActiveNotifications()
        {
            var now = DateTime.UtcNow;
            var notifications = await _context.SystemNotifications
                .Where(n => n.Active && (n.ExpiresAt == null || n.ExpiresAt > now))
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();

            return Ok(notifications);
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("all")]
        public async Task<ActionResult<IEnumerable<SystemNotification>>> GetAllNotifications()
        {
            var notifications = await _context.SystemNotifications
                .IgnoreQueryFilters()
                .OrderByDescending(n => n.CreatedAt)
                .ToListAsync();

            return Ok(notifications);
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost]
        public async Task<IActionResult> CreateNotification([FromBody] SystemNotification notification)
        {
            _context.SystemNotifications.Add(notification);
            await _context.SaveChangesAsync();
            return Ok(notification);
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteNotification(Guid id)
        {
            var notification = await _context.SystemNotifications.IgnoreQueryFilters().FirstOrDefaultAsync(n => n.Id == id);
            if (notification == null) return NotFound();

            _context.SystemNotifications.Remove(notification);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("{id}/toggle")]
        public async Task<IActionResult> ToggleNotification(Guid id)
        {
            var notification = await _context.SystemNotifications.IgnoreQueryFilters().FirstOrDefaultAsync(n => n.Id == id);
            if (notification == null) return NotFound();

            notification.Active = !notification.Active;
            await _context.SaveChangesAsync();
            return Ok(notification);
        }
    }
}
