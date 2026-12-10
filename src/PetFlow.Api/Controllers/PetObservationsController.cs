using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.PetShop;
using System.Security.Claims;

namespace PetFlow.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/pet-observations")]
    public class PetObservationsController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;

        public PetObservationsController(IPetFlowDbContext context)
        {
            _context = context;
        }

        [HttpGet("pet/{petId:guid}")]
        public async Task<ActionResult<List<PetObservationDto>>> GetByPet(Guid petId)
        {
            var observations = await _context.PetObservations
                .AsNoTracking()
                .Where(o => o.PetId == petId)
                .OrderByDescending(o => o.CreatedAt)
                .Select(o => new PetObservationDto
                {
                    Id = o.Id,
                    PetId = o.PetId,
                    PetAppointmentId = o.PetAppointmentId,
                    AuthorName = o.AuthorName,
                    Content = o.Content,
                    CreatedAt = o.CreatedAt
                })
                .ToListAsync();

            return Ok(observations);
        }

        [HttpPost]
        public async Task<ActionResult<PetObservationDto>> Create([FromBody] CreatePetObservationRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var petExists = await _context.Pets.AnyAsync(p => p.Id == request.PetId);
            if (!petExists)
                return BadRequest("Pet não encontrado neste estabelecimento.");

            var authorUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var authorName = User.FindFirstValue(ClaimTypes.Name) ?? "Equipe";

            var observation = new PetObservation
            {
                PetId = request.PetId,
                PetAppointmentId = request.PetAppointmentId,
                AuthorUserId = authorUserId,
                AuthorName = authorName,
                Content = request.Content.Trim()
            };

            _context.PetObservations.Add(observation);
            await _context.SaveChangesAsync();

            return Ok(new PetObservationDto
            {
                Id = observation.Id,
                PetId = observation.PetId,
                PetAppointmentId = observation.PetAppointmentId,
                AuthorName = observation.AuthorName,
                Content = observation.Content,
                CreatedAt = observation.CreatedAt
            });
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var observation = await _context.PetObservations.FirstOrDefaultAsync(o => o.Id == id);
            if (observation == null)
                return NotFound("Observação não encontrada.");

            _context.PetObservations.Remove(observation);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

