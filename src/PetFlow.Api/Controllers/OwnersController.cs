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
    [Route("api/owners")]
    public class OwnersController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;

        public OwnersController(IPetFlowDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Lista tutores com busca unificada por nome do Tutor, telefone ou nome do Pet.
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<List<OwnerDto>>> GetAll([FromQuery] string? search = null, [FromQuery] bool includeInactive = false)
        {
            var query = _context.Owners.AsNoTracking();

            if (!includeInactive)
                query = query.Where(o => o.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(o =>
                    o.FullName.ToLower().Contains(term) ||
                    (o.Phone != null && o.Phone.Contains(term)) ||
                    o.Pets.Any(p => !p.IsDeleted && p.Name.ToLower().Contains(term)));
            }

            var owners = await query
                .OrderBy(o => o.FullName)
                .Select(o => new OwnerDto
                {
                    Id = o.Id,
                    FullName = o.FullName,
                    Phone = o.Phone,
                    Email = o.Email,
                    Document = o.Document,
                    ZipCode = o.ZipCode,
                    Street = o.Street,
                    Number = o.Number,
                    Complement = o.Complement,
                    Neighborhood = o.Neighborhood,
                    City = o.City,
                    State = o.State,
                    DistanceKm = o.DistanceKm,
                    Notes = o.Notes,
                    IsActive = o.IsActive,
                    CreatedAt = o.CreatedAt,
                    Pets = o.Pets.Where(p => !p.IsDeleted).OrderBy(p => p.Name).Select(p => new PetSummaryDto
                    {
                        Id = p.Id,
                        OwnerId = p.OwnerId,
                        OwnerName = o.FullName,
                        OwnerPhone = o.Phone,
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
                    }).ToList()
                })
                .ToListAsync();

            return Ok(owners);
        }

        [HttpGet("{id:guid}")]
        public async Task<ActionResult<OwnerDto>> GetById(Guid id)
        {
            var owner = await _context.Owners
                .AsNoTracking()
                .Where(o => o.Id == id)
                .Select(o => new OwnerDto
                {
                    Id = o.Id,
                    FullName = o.FullName,
                    Phone = o.Phone,
                    Email = o.Email,
                    Document = o.Document,
                    ZipCode = o.ZipCode,
                    Street = o.Street,
                    Number = o.Number,
                    Complement = o.Complement,
                    Neighborhood = o.Neighborhood,
                    City = o.City,
                    State = o.State,
                    DistanceKm = o.DistanceKm,
                    Notes = o.Notes,
                    IsActive = o.IsActive,
                    CreatedAt = o.CreatedAt,
                    Pets = o.Pets.Where(p => !p.IsDeleted).OrderBy(p => p.Name).Select(p => new PetSummaryDto
                    {
                        Id = p.Id,
                        OwnerId = p.OwnerId,
                        OwnerName = o.FullName,
                        OwnerPhone = o.Phone,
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
                    }).ToList()
                })
                .FirstOrDefaultAsync();

            if (owner == null)
                return NotFound("Tutor não encontrado.");

            return Ok(owner);
        }

        [HttpPost]
        public async Task<ActionResult<OwnerDto>> Create([FromBody] SaveOwnerRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var owner = new Owner
            {
                FullName = request.FullName.Trim(),
                Phone = request.Phone?.Trim(),
                Email = request.Email?.Trim(),
                Document = request.Document?.Trim(),
                ZipCode = request.ZipCode?.Trim(),
                Street = request.Street?.Trim(),
                Number = request.Number?.Trim(),
                Complement = request.Complement?.Trim(),
                Neighborhood = request.Neighborhood?.Trim(),
                City = request.City?.Trim(),
                State = request.State?.Trim().ToUpperInvariant(),
                DistanceKm = request.DistanceKm,
                Notes = request.Notes?.Trim(),
                IsActive = request.IsActive
            };

            _context.Owners.Add(owner);
            await _context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = owner.Id }, new OwnerDto
            {
                Id = owner.Id,
                FullName = owner.FullName,
                Phone = owner.Phone,
                Email = owner.Email,
                Document = owner.Document,
                DistanceKm = owner.DistanceKm,
                IsActive = owner.IsActive,
                CreatedAt = owner.CreatedAt
            });
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] SaveOwnerRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var owner = await _context.Owners.FirstOrDefaultAsync(o => o.Id == id);
            if (owner == null)
                return NotFound("Tutor não encontrado.");

            owner.FullName = request.FullName.Trim();
            owner.Phone = request.Phone?.Trim();
            owner.Email = request.Email?.Trim();
            owner.Document = request.Document?.Trim();
            owner.ZipCode = request.ZipCode?.Trim();
            owner.Street = request.Street?.Trim();
            owner.Number = request.Number?.Trim();
            owner.Complement = request.Complement?.Trim();
            owner.Neighborhood = request.Neighborhood?.Trim();
            owner.City = request.City?.Trim();
            owner.State = request.State?.Trim().ToUpperInvariant();
            owner.DistanceKm = request.DistanceKm;
            owner.Notes = request.Notes?.Trim();
            owner.IsActive = request.IsActive;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var owner = await _context.Owners.FirstOrDefaultAsync(o => o.Id == id);
            if (owner == null)
                return NotFound("Tutor não encontrado.");

            owner.IsDeleted = true;
            owner.IsActive = false;
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

