using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.PetShop;

namespace PetFlow.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/pets")]
    public class PetsController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;

        public PetsController(IPetFlowDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<List<PetSummaryDto>>> GetAll([FromQuery] Guid? ownerId = null, [FromQuery] string? search = null)
        {
            var query = _context.Pets.AsNoTracking();

            if (ownerId.HasValue)
                query = query.Where(p => p.OwnerId == ownerId.Value);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(p =>
                    p.Name.ToLower().Contains(term) ||
                    p.Owner.FullName.ToLower().Contains(term));
            }

            var pets = await query
                .OrderBy(p => p.Name)
                .Select(p => new PetSummaryDto
                {
                    Id = p.Id,
                    OwnerId = p.OwnerId,
                    OwnerName = p.Owner.FullName,
                    OwnerPhone = p.Owner.Phone,
                    Name = p.Name,
                    Species = p.Species,
                    BreedId = p.BreedId,
                    BreedName = p.Breed != null ? p.Breed.Name : p.CustomBreedName,
                    Size = p.Size,
                    CoatType = p.CoatType,
                    WeightKg = p.WeightKg,
                    BirthDate = p.BirthDate,
                    Temperament = p.Temperament,
                    AllergiesOrAlerts = p.AllergiesOrAlerts,
                    PhotoUrl = p.PhotoUrl,
                    IsActive = p.IsActive
                })
                .ToListAsync();

            return Ok(pets);
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<PetSummaryDto>> GetById(Guid id)
        {
            var pet = await _context.Pets
                .AsNoTracking()
                .Where(p => p.Id == id)
                .Select(p => new PetSummaryDto
                {
                    Id = p.Id,
                    OwnerId = p.OwnerId,
                    OwnerName = p.Owner.FullName,
                    OwnerPhone = p.Owner.Phone,
                    Name = p.Name,
                    Species = p.Species,
                    BreedId = p.BreedId,
                    BreedName = p.Breed != null ? p.Breed.Name : p.CustomBreedName,
                    Size = p.Size,
                    CoatType = p.CoatType,
                    WeightKg = p.WeightKg,
                    BirthDate = p.BirthDate,
                    Temperament = p.Temperament,
                    AllergiesOrAlerts = p.AllergiesOrAlerts,
                    PhotoUrl = p.PhotoUrl,
                    IsActive = p.IsActive
                })
                .FirstOrDefaultAsync();

            if (pet == null)
                return NotFound("Pet não encontrado.");

            return Ok(pet);
        }

        [HttpPost]
        public async Task<ActionResult<PetSummaryDto>> Create([FromBody] SavePetRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Anti-IDOR: valida se o Tutor pertence ao Tenant atual
            var ownerExists = await _context.Owners.AnyAsync(o => o.Id == request.OwnerId);
            if (!ownerExists)
                return BadRequest("Tutor inválido ou não encontrado neste estabelecimento.");

            var pet = new Pet
            {
                OwnerId = request.OwnerId,
                Name = request.Name.Trim(),
                Species = request.Species,
                BreedId = request.BreedId,
                CustomBreedName = request.CustomBreedName?.Trim(),
                Size = request.Size,
                CoatType = request.CoatType,
                WeightKg = request.WeightKg,
                BirthDate = request.BirthDate,
                Temperament = request.Temperament?.Trim(),
                AllergiesOrAlerts = request.AllergiesOrAlerts?.Trim(),
                PhotoUrl = request.PhotoUrl?.Trim(),
                IsActive = request.IsActive
            };

            _context.Pets.Add(pet);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = pet.Id }, new PetSummaryDto
            {
                Id = pet.Id,
                OwnerId = pet.OwnerId,
                Name = pet.Name,
                Species = pet.Species,
                BreedId = pet.BreedId,
                Size = pet.Size,
                CoatType = pet.CoatType,
                IsActive = pet.IsActive
            });
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] SavePetRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var pet = await _context.Pets.FirstOrDefaultAsync(p => p.Id == id);
            if (pet == null)
                return NotFound("Pet não encontrado.");

            if (pet.OwnerId != request.OwnerId)
            {
                var ownerExists = await _context.Owners.AnyAsync(o => o.Id == request.OwnerId);
                if (!ownerExists)
                    return BadRequest("Tutor inválido.");
                pet.OwnerId = request.OwnerId;
            }

            pet.Name = request.Name.Trim();
            pet.Species = request.Species;
            pet.BreedId = request.BreedId;
            pet.CustomBreedName = request.CustomBreedName?.Trim();
            pet.Size = request.Size;
            pet.CoatType = request.CoatType;
            pet.WeightKg = request.WeightKg;
            pet.BirthDate = request.BirthDate;
            pet.Temperament = request.Temperament?.Trim();
            pet.AllergiesOrAlerts = request.AllergiesOrAlerts?.Trim();
            pet.PhotoUrl = request.PhotoUrl?.Trim();
            pet.IsActive = request.IsActive;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var pet = await _context.Pets.FirstOrDefaultAsync(p => p.Id == id);
            if (pet == null)
                return NotFound("Pet não encontrado.");

            pet.IsDeleted = true;
            pet.IsActive = false;
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

