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
    [Route("api/pet-plans")]
    public class PetPlansController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;

        public PetPlansController(IPetFlowDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<ActionResult<List<PetPlanDto>>> GetAll([FromQuery] bool includeInactive = false)
        {
            var query = _context.PetPlans.AsNoTracking();
            if (!includeInactive)
                query = query.Where(p => p.IsActive);

            var plans = await query
                .OrderBy(p => p.Name)
                .Select(p => new PetPlanDto
                {
                    Id = p.Id,
                    Name = p.Name,
                    Description = p.Description,
                    IncludedCredits = p.IncludedCredits,
                    ValidityDays = p.ValidityDays,
                    ApplicableSize = p.ApplicableSize,
                    Price = p.Price,
                    IsActive = p.IsActive
                })
                .ToListAsync();

            return Ok(plans);
        }

        [HttpPost]
        public async Task<ActionResult<PetPlanDto>> Create([FromBody] SavePetPlanRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var plan = new PetPlan
            {
                Name = request.Name.Trim(),
                Description = request.Description?.Trim(),
                IncludedCredits = request.IncludedCredits,
                ValidityDays = request.ValidityDays,
                ApplicableSize = request.ApplicableSize,
                Price = request.Price,
                IsActive = request.IsActive
            };

            _context.PetPlans.Add(plan);
            await _context.SaveChangesAsync();

            return Ok(new PetPlanDto
            {
                Id = plan.Id,
                Name = plan.Name,
                Description = plan.Description,
                IncludedCredits = plan.IncludedCredits,
                ValidityDays = plan.ValidityDays,
                ApplicableSize = plan.ApplicableSize,
                Price = plan.Price,
                IsActive = plan.IsActive
            });
        }

        [HttpGet("subscriptions")]
        public async Task<ActionResult<List<PetPlanSubscriptionDto>>> GetSubscriptions([FromQuery] Guid? ownerId = null, [FromQuery] Guid? petId = null, [FromQuery] bool onlyActive = false)
        {
            var query = _context.PetPlanSubscriptions.AsNoTracking();

            if (ownerId.HasValue)
                query = query.Where(s => s.OwnerId == ownerId.Value);

            if (petId.HasValue)
                query = query.Where(s => s.PetId == petId.Value);

            if (onlyActive)
                query = query.Where(s => s.Status == PetPlanStatus.Active && s.UsedCredits < s.TotalCredits);

            var subs = await query
                .OrderByDescending(s => s.CreatedAt)
                .Select(s => new PetPlanSubscriptionDto
                {
                    Id = s.Id,
                    OwnerId = s.OwnerId,
                    OwnerName = s.Owner.FullName,
                    PetId = s.PetId,
                    PetName = s.Pet.Name,
                    PetPlanId = s.PetPlanId,
                    PlanName = s.PetPlan.Name,
                    TotalCredits = s.TotalCredits,
                    UsedCredits = s.UsedCredits,
                    RemainingCredits = s.TotalCredits - s.UsedCredits,
                    StartDate = s.StartDate,
                    ExpirationDate = s.ExpirationDate,
                    Status = s.Status
                })
                .ToListAsync();

            return Ok(subs);
        }

        [HttpPost("subscriptions")]
        public async Task<ActionResult<PetPlanSubscriptionDto>> Subscribe([FromBody] CreatePetPlanSubscriptionRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Anti-IDOR: valida Pet pertence ao Owner e ambos ao Tenant atual
            var pet = await _context.Pets
                .Include(p => p.Owner)
                .FirstOrDefaultAsync(p => p.Id == request.PetId && p.OwnerId == request.OwnerId);

            if (pet == null)
                return BadRequest("Pet não encontrado ou não pertence ao tutor informado.");

            var plan = await _context.PetPlans.FirstOrDefaultAsync(p => p.Id == request.PetPlanId && p.IsActive);
            if (plan == null)
                return BadRequest("Pacote não encontrado ou inativo.");

            var now = DateTime.UtcNow;
            var subscription = new PetPlanSubscription
            {
                OwnerId = request.OwnerId,
                PetId = request.PetId,
                PetPlanId = plan.Id,
                TotalCredits = plan.IncludedCredits,
                UsedCredits = 0,
                StartDate = now,
                ExpirationDate = now.AddDays(plan.ValidityDays),
                Status = PetPlanStatus.Active
            };

            _context.PetPlanSubscriptions.Add(subscription);
            await _context.SaveChangesAsync();

            return Ok(new PetPlanSubscriptionDto
            {
                Id = subscription.Id,
                OwnerId = subscription.OwnerId,
                OwnerName = pet.Owner.FullName,
                PetId = subscription.PetId,
                PetName = pet.Name,
                PetPlanId = subscription.PetPlanId,
                PlanName = plan.Name,
                TotalCredits = subscription.TotalCredits,
                UsedCredits = subscription.UsedCredits,
                RemainingCredits = subscription.RemainingCredits,
                StartDate = subscription.StartDate,
                ExpirationDate = subscription.ExpirationDate,
                Status = subscription.Status
            });
        }
    }
}

