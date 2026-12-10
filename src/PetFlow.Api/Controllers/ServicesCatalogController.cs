using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Domain.Enums;
using PetFlow.Shared.DTOs.PetShop;

namespace PetFlow.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/services-catalog")]
    public class ServicesCatalogController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;

        public ServicesCatalogController(IPetFlowDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<List<ServiceCatalogDto>>> GetAll([FromQuery] PetSize? size = null, [FromQuery] bool includeInactive = false)
        {
            var query = _context.ServiceCatalogs.AsNoTracking();

            if (!includeInactive)
                query = query.Where(s => s.IsActive);

            if (size.HasValue)
                query = query.Where(s => s.ApplicableSize == null || s.ApplicableSize == size.Value);

            var services = await query
                .OrderBy(s => s.Name)
                .Select(s => new ServiceCatalogDto
                {
                    Id = s.Id,
                    Name = s.Name,
                    Description = s.Description,
                    ApplicableSize = s.ApplicableSize,
                    DefaultDurationMinutes = s.DefaultDurationMinutes,
                    BasePrice = s.BasePrice,
                    IsActive = s.IsActive
                })
                .ToListAsync();

            return Ok(services);
        }

        [HttpPost]
        public async Task<ActionResult<ServiceCatalogDto>> Create([FromBody] SaveServiceCatalogRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var service = new ServiceCatalog
            {
                Name = request.Name.Trim(),
                Description = request.Description?.Trim(),
                ApplicableSize = request.ApplicableSize,
                DefaultDurationMinutes = request.DefaultDurationMinutes,
                BasePrice = request.BasePrice,
                IsActive = request.IsActive
            };

            _context.ServiceCatalogs.Add(service);
            await _context.SaveChangesAsync();

            return Ok(new ServiceCatalogDto
            {
                Id = service.Id,
                Name = service.Name,
                Description = service.Description,
                ApplicableSize = service.ApplicableSize,
                DefaultDurationMinutes = service.DefaultDurationMinutes,
                BasePrice = service.BasePrice,
                IsActive = service.IsActive
            });
        }

        [HttpPut("{id:guid}")]
        public async Task<IActionResult> Update(Guid id, [FromBody] SaveServiceCatalogRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var service = await _context.ServiceCatalogs.FirstOrDefaultAsync(s => s.Id == id);
            if (service == null)
                return NotFound("Serviço não encontrado.");

            service.Name = request.Name.Trim();
            service.Description = request.Description?.Trim();
            service.ApplicableSize = request.ApplicableSize;
            service.DefaultDurationMinutes = request.DefaultDurationMinutes;
            service.BasePrice = request.BasePrice;
            service.IsActive = request.IsActive;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var service = await _context.ServiceCatalogs.FirstOrDefaultAsync(s => s.Id == id);
            if (service == null)
                return NotFound("Serviço não encontrado.");

            service.IsActive = false;
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

