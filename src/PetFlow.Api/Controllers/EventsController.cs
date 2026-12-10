using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Compliance;

namespace PetFlow.Api.Controllers
{
    /// <summary>
    /// EVT-01: Gestão de Eventos, Cursos & Workshops do estúdio com controle de vagas e lista de presença.
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class EventsController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;

        public EventsController(IPetFlowDbContext context, ICurrentUserService currentUserService)
        {
            _context = context;
            _currentUserService = currentUserService;
        }

        [HttpGet]
        public async Task<ActionResult<List<StudioEventDto>>> GetAll()
        {
            var events = await _context.StudioEvents
                .AsNoTracking()
                .Include(e => e.Registrations)
                .OrderByDescending(e => e.EventDate)
                .ToListAsync();

            return Ok(events.Select(MapToDto).ToList());
        }

        [HttpPost]
        public async Task<ActionResult<StudioEventDto>> Create([FromBody] CreateStudioEventRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var ev = new StudioEvent
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUserService.TenantId,
                Title = request.Title.Trim(),
                Description = request.Description,
                EventDate = request.EventDate,
                Location = request.Location,
                Price = Math.Max(0, request.Price),
                MaxCapacity = Math.Max(1, request.MaxCapacity),
                Active = true,
                CreatedAt = DateTime.UtcNow
            };

            _context.StudioEvents.Add(ev);
            await _context.SaveChangesAsync();
            return Ok(MapToDto(ev));
        }

        [HttpPost("{eventId:guid}/register")]
        public async Task<ActionResult<EventRegistrationDto>> RegisterParticipant(Guid eventId, [FromBody] RegisterEventParticipantRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var ev = await _context.StudioEvents
                .Include(e => e.Registrations)
                .FirstOrDefaultAsync(e => e.Id == eventId);

            if (ev == null) return NotFound("Evento não encontrado.");
            if (ev.Registrations.Count >= ev.MaxCapacity)
                return BadRequest($"Capacidade máxima atingida ({ev.MaxCapacity} vagas).");

            var reg = new EventRegistration
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUserService.TenantId,
                StudioEventId = ev.Id,
                PatientId = request.PatientId,
                ParticipantName = request.ParticipantName.Trim(),
                ParticipantPhone = request.ParticipantPhone,
                ParticipantEmail = request.ParticipantEmail,
                Paid = request.Paid,
                Attended = false,
                RegisteredAt = DateTime.UtcNow
            };

            _context.EventRegistrations.Add(reg);
            await _context.SaveChangesAsync();

            return Ok(new EventRegistrationDto
            {
                Id = reg.Id,
                StudioEventId = reg.StudioEventId,
                PatientId = reg.PatientId,
                ParticipantName = reg.ParticipantName,
                ParticipantPhone = reg.ParticipantPhone,
                ParticipantEmail = reg.ParticipantEmail,
                Paid = reg.Paid,
                Attended = reg.Attended,
                RegisteredAt = reg.RegisteredAt
            });
        }

        [HttpPatch("registrations/{regId:guid}/attendance")]
        public async Task<IActionResult> ToggleAttendance(Guid regId)
        {
            var reg = await _context.EventRegistrations.FirstOrDefaultAsync(r => r.Id == regId);
            if (reg == null) return NotFound("Inscrição não encontrada.");

            reg.Attended = !reg.Attended;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpPatch("registrations/{regId:guid}/paid")]
        public async Task<IActionResult> TogglePaid(Guid regId)
        {
            var reg = await _context.EventRegistrations.FirstOrDefaultAsync(r => r.Id == regId);
            if (reg == null) return NotFound("Inscrição não encontrada.");

            reg.Paid = !reg.Paid;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpPut("{eventId:guid}")]
        public async Task<ActionResult<StudioEventDto>> Update(Guid eventId, [FromBody] CreateStudioEventRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var ev = await _context.StudioEvents.Include(e => e.Registrations).FirstOrDefaultAsync(e => e.Id == eventId);
            if (ev == null) return NotFound("Evento não encontrado.");

            ev.Title = request.Title.Trim();
            ev.Description = request.Description;
            ev.EventDate = request.EventDate;
            ev.Location = request.Location;
            ev.Price = Math.Max(0, request.Price);
            ev.MaxCapacity = Math.Max(1, request.MaxCapacity);

            await _context.SaveChangesAsync();
            return Ok(MapToDto(ev));
        }

        [HttpPatch("{eventId:guid}/toggle-active")]
        public async Task<IActionResult> ToggleActive(Guid eventId)
        {
            var ev = await _context.StudioEvents.FirstOrDefaultAsync(e => e.Id == eventId);
            if (ev == null) return NotFound("Evento não encontrado.");

            ev.Active = !ev.Active;
            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{eventId:guid}")]
        public async Task<IActionResult> Delete(Guid eventId)
        {
            var ev = await _context.StudioEvents.Include(e => e.Registrations).FirstOrDefaultAsync(e => e.Id == eventId);
            if (ev == null) return NotFound("Evento não encontrado.");

            _context.EventRegistrations.RemoveRange(ev.Registrations);
            _context.StudioEvents.Remove(ev);
            await _context.SaveChangesAsync();
            return NoContent();
        }

        private static StudioEventDto MapToDto(StudioEvent e) => new()
        {
            Id = e.Id,
            Title = e.Title,
            Description = e.Description,
            EventDate = e.EventDate,
            Location = e.Location,
            Price = e.Price,
            MaxCapacity = e.MaxCapacity,
            Active = e.Active,
            EnrolledCount = e.Registrations.Count,
            Registrations = e.Registrations.OrderBy(r => r.ParticipantName).Select(r => new EventRegistrationDto
            {
                Id = r.Id,
                StudioEventId = r.StudioEventId,
                PatientId = r.PatientId,
                ParticipantName = r.ParticipantName,
                ParticipantPhone = r.ParticipantPhone,
                ParticipantEmail = r.ParticipantEmail,
                Paid = r.Paid,
                Attended = r.Attended,
                RegisteredAt = r.RegisteredAt
            }).ToList()
        };
    }
}
