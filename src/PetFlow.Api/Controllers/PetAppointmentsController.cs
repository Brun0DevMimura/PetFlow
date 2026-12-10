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
    [Route("api/pet-appointments")]
    public class PetAppointmentsController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;

        public PetAppointmentsController(IPetFlowDbContext context, ICurrentUserService currentUserService)
        {
            _context = context;
            _currentUserService = currentUserService;
        }

        [HttpGet]
        public async Task<ActionResult<List<PetAppointmentDto>>> GetAll([FromQuery] DateTime? from = null, [FromQuery] DateTime? to = null, [FromQuery] PetAppointmentStatus? status = null)
        {
            var query = _context.PetAppointments.AsNoTracking();

            if (from.HasValue)
                query = query.Where(a => a.Start >= from.Value);

            if (to.HasValue)
                query = query.Where(a => a.Start <= to.Value);

            if (status.HasValue)
                query = query.Where(a => a.Status == status.Value);

            var appointments = await query
                .OrderBy(a => a.Start)
                .Select(a => new PetAppointmentDto
                {
                    Id = a.Id,
                    OwnerId = a.OwnerId,
                    OwnerName = a.Owner.FullName,
                    OwnerPhone = a.Owner.Phone,
                    PetId = a.PetId,
                    PetName = a.Pet.Name,
                    PetSize = a.Pet.Size,
                    PetAlerts = a.Pet.AllergiesOrAlerts,
                    ProfessionalId = a.ProfessionalId,
                    Start = a.Start,
                    End = a.End,
                    Status = a.Status,
                    UsesTaxiDog = a.UsesTaxiDog,
                    TaxiDogFee = a.TaxiDogFee,
                    TotalAmount = a.TotalAmount,
                    CheckInNotes = a.CheckInNotes,
                    PetPlanSubscriptionId = a.PetPlanSubscriptionId,
                    CreditDeducted = a.CreditDeducted,
                    Items = a.Items.Select(i => new PetAppointmentItemDto
                    {
                        Id = i.Id,
                        ServiceCatalogId = i.ServiceCatalogId,
                        ServiceName = i.ServiceName,
                        UnitPrice = i.UnitPrice,
                        DurationMinutes = i.DurationMinutes
                    }).ToList()
                })
                .ToListAsync();

            return Ok(appointments);
        }

        [HttpPost]
        public async Task<ActionResult<PetAppointmentDto>> Create([FromBody] CreatePetAppointmentRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            // Anti-IDOR: valida se o Pet pertence ao Owner e ao Tenant atual
            var pet = await _context.Pets
                .Include(p => p.Owner)
                .FirstOrDefaultAsync(p => p.Id == request.PetId && p.OwnerId == request.OwnerId);

            if (pet == null)
                return BadRequest("Pet não encontrado ou não pertence ao tutor informado.");

            // Carrega serviços do catálogo no backend (nunca confiar em preços do frontend)
            var services = await _context.ServiceCatalogs
                .AsNoTracking()
                .Where(s => request.ServiceCatalogIds.Contains(s.Id) && s.IsActive)
                .ToListAsync();

            if (!services.Any())
                return BadRequest("Nenhum serviço válido encontrado.");

            // Valida pacote (se informado)
            PetPlanSubscription? subscription = null;
            if (request.PetPlanSubscriptionId.HasValue)
            {
                subscription = await _context.PetPlanSubscriptions
                    .FirstOrDefaultAsync(s => s.Id == request.PetPlanSubscriptionId.Value && s.PetId == pet.Id && s.Status == PetPlanStatus.Active);

                if (subscription == null || subscription.RemainingCredits <= 0)
                    return BadRequest("Pacote inválido, expirado ou sem créditos disponíveis.");
            }

            // Calcula taxa de Táxi Dog no backend usando configurações do Tenant
            decimal taxiDogFee = 0;
            if (request.UsesTaxiDog)
            {
                var tenant = await _context.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _currentUserService.TenantId);
                if (tenant != null)
                {
                    var distanceKm = pet.Owner.DistanceKm ?? 0;
                    taxiDogFee = tenant.HomeCareFixedFee + (distanceKm * tenant.HomeCareCostPerKm);
                }
            }

            var totalMinutes = Math.Max(15, services.Sum(s => s.DefaultDurationMinutes));
            var servicesTotal = subscription != null ? 0 : services.Sum(s => s.BasePrice);
            var totalAmount = servicesTotal + taxiDogFee;

            var appointment = new PetAppointment
            {
                OwnerId = request.OwnerId,
                PetId = request.PetId,
                ProfessionalId = request.ProfessionalId,
                Start = request.Start,
                End = request.Start.AddMinutes(totalMinutes),
                Status = PetAppointmentStatus.Scheduled,
                UsesTaxiDog = request.UsesTaxiDog,
                TaxiDogFee = taxiDogFee,
                TotalAmount = totalAmount,
                CheckInNotes = request.CheckInNotes?.Trim(),
                PetPlanSubscriptionId = subscription?.Id,
                Items = services.Select(s => new PetAppointmentItem
                {
                    ServiceCatalogId = s.Id,
                    ServiceName = s.Name,
                    UnitPrice = s.BasePrice,
                    DurationMinutes = s.DefaultDurationMinutes
                }).ToList()
            };

            _context.PetAppointments.Add(appointment);
            await _context.SaveChangesAsync();

            return Ok(new PetAppointmentDto
            {
                Id = appointment.Id,
                OwnerId = appointment.OwnerId,
                OwnerName = pet.Owner.FullName,
                OwnerPhone = pet.Owner.Phone,
                PetId = appointment.PetId,
                PetName = pet.Name,
                PetSize = pet.Size,
                PetAlerts = pet.AllergiesOrAlerts,
                ProfessionalId = appointment.ProfessionalId,
                Start = appointment.Start,
                End = appointment.End,
                Status = appointment.Status,
                UsesTaxiDog = appointment.UsesTaxiDog,
                TaxiDogFee = appointment.TaxiDogFee,
                TotalAmount = appointment.TotalAmount,
                CheckInNotes = appointment.CheckInNotes,
                PetPlanSubscriptionId = appointment.PetPlanSubscriptionId,
                CreditDeducted = appointment.CreditDeducted,
                Items = appointment.Items.Select(i => new PetAppointmentItemDto
                {
                    Id = i.Id,
                    ServiceCatalogId = i.ServiceCatalogId,
                    ServiceName = i.ServiceName,
                    UnitPrice = i.UnitPrice,
                    DurationMinutes = i.DurationMinutes
                }).ToList()
            });
        }

        /// <summary>
        /// Endpoint rápido de troca de status do workflow (CheckIn -> Banho -> Secagem/Tosa -> Pronto -> Entregue).
        /// Realiza baixa automática de crédito do pacote ao marcar Pronto ou Entregue.
        /// </summary>
        [HttpPatch("{id:guid}/status")]
        public async Task<IActionResult> UpdateStatus(Guid id, [FromBody] UpdatePetAppointmentStatusRequest request)
        {
            var appointment = await _context.PetAppointments
                .Include(a => a.PetPlanSubscription)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (appointment == null)
                return NotFound("Agendamento não encontrado.");

            appointment.Status = request.Status;

            if (!string.IsNullOrWhiteSpace(request.CheckInNotes))
                appointment.CheckInNotes = request.CheckInNotes.Trim();

            // Baixa automática de crédito do pacote ao concluir (Pronto ou Entregue)
            if (!appointment.CreditDeducted &&
                appointment.PetPlanSubscription != null &&
                (request.Status == PetAppointmentStatus.Ready || request.Status == PetAppointmentStatus.Delivered))
            {
                appointment.PetPlanSubscription.UsedCredits += 1;
                if (appointment.PetPlanSubscription.UsedCredits >= appointment.PetPlanSubscription.TotalCredits)
                {
                    appointment.PetPlanSubscription.Status = PetPlanStatus.Exhausted;
                }
                appointment.CreditDeducted = true;
            }

            await _context.SaveChangesAsync();
            return Ok(new { appointment.Id, appointment.Status, appointment.CreditDeducted });
        }

        [HttpDelete("{id:guid}")]
        public async Task<IActionResult> Delete(Guid id)
        {
            var appointment = await _context.PetAppointments.FirstOrDefaultAsync(a => a.Id == id);
            if (appointment == null)
                return NotFound("Agendamento não encontrado.");

            _context.PetAppointments.Remove(appointment);
            await _context.SaveChangesAsync();
            return NoContent();
        }
    }
}

