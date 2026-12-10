using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Enums;
using PetFlow.Shared.DTOs.PetShop;

namespace PetFlow.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/pet-breeds")]
    public class PetBreedsController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;

        public PetBreedsController(IPetFlowDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<List<PetBreedDto>>> GetAll([FromQuery] PetSpecies? species = null, [FromQuery] string? search = null)
        {
            var query = _context.PetBreeds.AsNoTracking();

            if (species.HasValue)
                query = query.Where(b => b.Species == species.Value);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(b => b.Name.ToLower().Contains(term));
            }

            var breeds = await query
                .OrderBy(b => b.Name)
                .Select(b => new PetBreedDto
                {
                    Id = b.Id,
                    Name = b.Name,
                    Species = b.Species,
                    DefaultSize = b.DefaultSize,
                    DefaultCoatType = b.DefaultCoatType
                })
                .ToListAsync();

            return Ok(breeds);
        }
    }
}

