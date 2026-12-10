using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Domain.Enums;
using PetFlow.Shared.DTOs.Plans;
using PetFlow.Shared.Utils;

namespace PetFlow.Infrastructure.Services
{
    public class PlanService : IPlanService
    {
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService? _currentUserService;

        public PlanService(IPetFlowDbContext context, ICurrentUserService? currentUserService = null)
        {
            _context = context;
            _currentUserService = currentUserService;
        }

        public async Task<List<PlanDto>> GetAllAsync(bool includeInactive = false)
        {
            var query = _context.Plans.AsQueryable();
            if (!includeInactive)
            {
                query = query.Where(p => p.Active);
            }

            var plans = await query
                .OrderByDescending(p => p.Active)
                .ThenBy(p => p.Name)
                .ToListAsync();

            var activeStudentCounts = await _context.PatientPlans
                .Where(pp => pp.Active)
                .GroupBy(pp => pp.PlanId)
                .Select(g => new { PlanId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.PlanId, x => x.Count);

            return plans.Select(p =>
            {
                activeStudentCounts.TryGetValue(p.Id, out int count);
                return MapToDto(p, count);
            }).ToList();
        }

        public async Task<PlanDto?> GetByIdAsync(Guid id)
        {
            var plan = await _context.Plans.FindAsync(id);
            if (plan == null) return null;

            var activeStudents = await _context.PatientPlans
                .CountAsync(pp => pp.PlanId == id && pp.Active);

            return MapToDto(plan, activeStudents);
        }

        public async Task<Guid> CreateAsync(CreatePlanDto dto)
        {
            var plan = new Plan
            {
                Id = Guid.NewGuid(),
                Name = dto.Name.Trim(),
                Price = dto.Price,
                Description = dto.Description?.Trim(),
                DefaultSessionsCount = dto.DefaultSessionsCount,
                Type = Enum.TryParse<PlanType>(dto.Type, true, out var pType) ? pType : PlanType.Monthly,
                Active = dto.Active,
                CreatedAt = DateTime.UtcNow
            };

            if (_currentUserService != null && _currentUserService.TenantId != Guid.Empty)
            {
                plan.TenantId = _currentUserService.TenantId;
            }

            _context.Plans.Add(plan);
            await _context.SaveChangesAsync();

            return plan.Id;
        }

        public async Task UpdateAsync(UpdatePlanDto dto)
        {
            var plan = await _context.Plans.FindAsync(dto.Id);
            if (plan == null) throw new KeyNotFoundException("Plano não encontrado.");

            plan.Name = dto.Name.Trim();
            plan.Price = dto.Price;
            plan.Description = dto.Description?.Trim();
            plan.DefaultSessionsCount = dto.DefaultSessionsCount;
            plan.Type = Enum.TryParse<PlanType>(dto.Type, true, out var pType) ? pType : PlanType.Monthly;
            plan.Active = dto.Active;

            await _context.SaveChangesAsync();
        }

        public async Task ToggleStatusAsync(Guid id)
        {
            var plan = await _context.Plans.FindAsync(id);
            if (plan == null) throw new KeyNotFoundException("Plano não encontrado.");

            plan.Active = !plan.Active;
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Guid id)
        {
            var plan = await _context.Plans.FindAsync(id);
            if (plan == null) throw new KeyNotFoundException("Plano não encontrado.");

            // Check if plan is in use
            var inUse = await _context.PatientPlans.AnyAsync(pp => pp.PlanId == id);
            if (inUse)
            {
                throw new InvalidOperationException("Este plano não pode ser excluído pois existem alunos vinculados a ele. Você pode desativá-lo para ocultá-lo de novas matrículas.");
            }

            _context.Plans.Remove(plan);
            await _context.SaveChangesAsync();
        }

        // Patient Plans
        public async Task<List<PatientPlanDto>> GetPatientPlansAsync(Guid patientId)
        {
            var patientPlans = await _context.PatientPlans
                .Include(pp => pp.Plan)
                .Where(pp => pp.PatientId == patientId)
                .OrderByDescending(pp => pp.StartDate)
                .ToListAsync();

            return patientPlans.Select(pp => new PatientPlanDto
            {
                Id = pp.Id,
                PatientId = pp.PatientId,
                PlanId = pp.PlanId,
                PlanName = pp.Plan?.Name ?? "",
                PlanDescription = pp.Plan?.Description,
                PlanPrice = pp.Plan?.Price ?? 0,
                Price = pp.Price,
                TotalSessions = pp.TotalSessions,
                UsedSessions = pp.UsedSessions,
                PaymentDay = pp.PaymentDay,
                StartDate = pp.StartDate,
                EndDate = pp.EndDate,
                Active = pp.Active
            }).ToList();
        }

        public async Task<Guid> AddPatientPlanAsync(CreatePatientPlanDto dto)
        {
            var initialUsedSessions = Math.Max(0, dto.UsedSessions);
            if (dto.TotalSessions.HasValue && initialUsedSessions > dto.TotalSessions.Value)
            {
                initialUsedSessions = dto.TotalSessions.Value;
            }

            var patientPlan = new PatientPlan
            {
                Id = Guid.NewGuid(),
                PatientId = dto.PatientId,
                PlanId = dto.PlanId,
                Price = dto.Price,
                TotalSessions = dto.TotalSessions,
                PaymentDay = dto.PaymentDay,
                UsedSessions = initialUsedSessions,
                StartDate = dto.StartDate,
                EndDate = dto.EndDate,
                Active = true
            };

            if (_currentUserService != null && _currentUserService.TenantId != Guid.Empty)
            {
                patientPlan.TenantId = _currentUserService.TenantId;
            }

            _context.PatientPlans.Add(patientPlan);
            await _context.SaveChangesAsync();

            return patientPlan.Id;
        }

        public async Task RemovePatientPlanAsync(Guid patientPlanId)
        {
            var patientPlan = await _context.PatientPlans.FindAsync(patientPlanId);
            if (patientPlan == null) throw new KeyNotFoundException("Vínculo de plano não encontrado.");

            // 1. Marcar pagamentos pendentes como sem plano associado
            var payments = await _context.Payments
                .Where(p => p.PatientPlanId == patientPlanId)
                .ToListAsync();

            foreach (var payment in payments)
            {
                payment.PatientPlanId = null;
            }

            // 2. Remover o vínculo
            _context.PatientPlans.Remove(patientPlan);
            await _context.SaveChangesAsync();
        }

        public async Task TogglePatientPlanStatusAsync(Guid patientPlanId)
        {
            var patientPlan = await _context.PatientPlans.FindAsync(patientPlanId);
            if (patientPlan == null) throw new KeyNotFoundException("Vínculo de plano não encontrado.");

            patientPlan.Active = !patientPlan.Active;
            await _context.SaveChangesAsync();
        }

        public async Task UpdatePatientPlanAsync(UpdatePatientPlanDto dto)
        {
            var patientPlan = await _context.PatientPlans.FindAsync(dto.Id);
            if (patientPlan == null) throw new KeyNotFoundException("Vínculo de plano não encontrado.");

            var updatedUsedSessions = Math.Max(0, dto.UsedSessions);
            if (dto.TotalSessions.HasValue && updatedUsedSessions > dto.TotalSessions.Value)
            {
                updatedUsedSessions = dto.TotalSessions.Value;
            }

            patientPlan.Price = dto.Price;
            patientPlan.TotalSessions = dto.TotalSessions;
            patientPlan.UsedSessions = updatedUsedSessions;
            patientPlan.PaymentDay = dto.PaymentDay;
            patientPlan.StartDate = dto.StartDate;
            patientPlan.EndDate = dto.EndDate;
            patientPlan.Active = dto.Active;

            await _context.SaveChangesAsync();
        }

        public async Task<Guid> RenewPatientPlanAsync(RenewPatientPlanDto dto)
        {
            var currentPlan = await _context.PatientPlans
                .Include(pp => pp.Plan)
                .FirstOrDefaultAsync(pp => pp.Id == dto.CurrentPatientPlanId);

            if (currentPlan == null)
                throw new KeyNotFoundException("Plano anterior a renovar não encontrado.");

            int? newTotalSessions = dto.TotalSessions ?? currentPlan.TotalSessions;

            // Se solicitado reaproveitar sessões não utilizadas do ciclo anterior
            if (dto.CarryOverRemainingSessions && currentPlan.TotalSessions.HasValue)
            {
                var remainingFromOld = Math.Max(0, currentPlan.TotalSessions.Value - currentPlan.UsedSessions);
                if (remainingFromOld > 0 && newTotalSessions.HasValue)
                {
                    newTotalSessions += remainingFromOld;
                }
            }

            if (dto.DeactivatePreviousPlan)
            {
                currentPlan.Active = false;
            }

            var newPatientPlan = new PatientPlan
            {
                Id = Guid.NewGuid(),
                PatientId = currentPlan.PatientId,
                PlanId = currentPlan.PlanId,
                Price = dto.Price > 0 ? dto.Price : currentPlan.Price,
                TotalSessions = newTotalSessions,
                PaymentDay = dto.PaymentDay ?? currentPlan.PaymentDay,
                UsedSessions = Math.Max(0, dto.UsedSessions),
                StartDate = dto.StartDate,
                EndDate = dto.EndDate,
                Active = true
            };

            if (_currentUserService != null && _currentUserService.TenantId != Guid.Empty)
            {
                newPatientPlan.TenantId = _currentUserService.TenantId;
            }

            _context.PatientPlans.Add(newPatientPlan);
            await _context.SaveChangesAsync();

            return newPatientPlan.Id;
        }

        public async Task<RetroactiveSessionsCheckResultDto> CheckRetroactiveSessionsAsync(Guid patientId, DateTime startDate, DateTime? endDate)
        {
            var tzId = TimeZoneHelper.DefaultTimeZoneId;
            if (_currentUserService != null && _currentUserService.TenantId != Guid.Empty)
            {
                var tenant = await _context.Tenants.FirstOrDefaultAsync(t => t.Id == _currentUserService.TenantId);
                if (!string.IsNullOrWhiteSpace(tenant?.TimeZoneId))
                {
                    tzId = tenant.TimeZoneId;
                }
            }

            // Normalização de fuso horário segura para cobrir todo o dia
            var startUtc = DateTime.SpecifyKind(startDate.Date, DateTimeKind.Utc);
            var endLimit = endDate?.Date ?? TimeZoneHelper.GetTodayDate(tzId);
            var endUtc = DateTime.SpecifyKind(endLimit.Date.AddDays(1).AddTicks(-1), DateTimeKind.Utc);

            var sessions = await _context.Appointments
                .Include(a => a.ServiceType)
                .Where(a => a.PatientId == patientId &&
                            (a.Status == AppointmentStatus.Completed || a.Status == AppointmentStatus.Absent) &&
                            a.Start >= startUtc &&
                            a.Start <= endUtc)
                .OrderBy(a => a.Start)
                .Select(a => new RetroactiveSessionItemDto
                {
                    AppointmentId = a.Id,
                    Start = a.Start,
                    Status = a.Status == AppointmentStatus.Completed ? "Concluído" : "Falta",
                    ServiceTypeName = a.ServiceType != null ? a.ServiceType.Name : null,
                    ProfessionalName = a.ProfessionalId
                })
                .ToListAsync();

            return new RetroactiveSessionsCheckResultDto
            {
                CompletedOrAbsentCount = sessions.Count,
                StartDate = startDate,
                EndDate = endLimit,
                Sessions = sessions
            };
        }

        public async Task<List<PlanStudentLinkDto>> GetPlanStudentsAsync(Guid planId)
        {
            return await _context.PatientPlans
                .Include(pp => pp.Patient)
                .Where(pp => pp.PlanId == planId && pp.Active)
                .OrderBy(pp => pp.Patient != null ? pp.Patient.FullName : "")
                .Select(pp => new PlanStudentLinkDto
                {
                    PatientPlanId = pp.Id,
                    PatientId = pp.PatientId,
                    PatientName = pp.Patient != null ? pp.Patient.FullName : "Paciente",
                    PatientPhone = pp.Patient != null ? pp.Patient.Phone : "",
                    CurrentPrice = pp.Price,
                    TotalSessions = pp.TotalSessions,
                    UsedSessions = pp.UsedSessions,
                    PaymentDay = pp.PaymentDay,
                    StartDate = pp.StartDate,
                    Active = pp.Active
                })
                .ToListAsync();
        }

        public async Task<int> PropagatePlanAdjustmentAsync(Guid planId, PropagatePlanAdjustmentRequest request)
        {
            var plan = await _context.Plans.FirstOrDefaultAsync(p => p.Id == planId);
            if (plan == null) throw new KeyNotFoundException("Plano não encontrado.");

            plan.Price = request.NewPrice;
            if (request.NewDefaultSessionsCount.HasValue)
            {
                plan.DefaultSessionsCount = request.NewDefaultSessionsCount.Value;
            }

            var activeLinks = await _context.PatientPlans
                .Where(pp => pp.PlanId == planId && pp.Active)
                .ToListAsync();

            foreach (var link in activeLinks)
            {
                link.Price = request.NewPrice;
                if (request.NewDefaultSessionsCount.HasValue)
                {
                    link.TotalSessions = request.NewDefaultSessionsCount.Value;
                }
            }

            if (request.UpdatePendingPayments && activeLinks.Any())
            {
                var linkIds = activeLinks.Select(l => l.Id).ToList();
                var pendingPayments = await _context.Payments
                    .Where(p => p.PatientPlanId.HasValue && linkIds.Contains(p.PatientPlanId.Value)
                                && p.Status == PaymentStatus.Pending)
                    .ToListAsync();

                foreach (var payment in pendingPayments)
                {
                    payment.Amount = request.NewPrice;
                }
            }

            await _context.SaveChangesAsync();
            return activeLinks.Count;
        }

        public async Task<int> BulkMigratePlanAsync(BulkMigratePlanRequest request)
        {
            if (request.PatientPlanIds == null || !request.PatientPlanIds.Any())
                return 0;

            var targetPlan = await _context.Plans.FirstOrDefaultAsync(p => p.Id == request.TargetPlanId && p.Active);
            if (targetPlan == null) throw new KeyNotFoundException("Plano de destino não encontrado ou inativo.");

            var links = await _context.PatientPlans
                .Where(pp => request.PatientPlanIds.Contains(pp.Id))
                .ToListAsync();

            foreach (var link in links)
            {
                link.PlanId = targetPlan.Id;
                if (request.UpdatePriceToTargetPlan)
                {
                    link.Price = targetPlan.Price;
                    if (targetPlan.DefaultSessionsCount.HasValue)
                    {
                        link.TotalSessions = targetPlan.DefaultSessionsCount.Value;
                    }
                }
            }

            await _context.SaveChangesAsync();
            return links.Count;
        }

        private static PlanDto MapToDto(Plan p, int activeStudentsCount = 0) => new()
        {
            Id = p.Id,
            Name = p.Name,
            Price = p.Price,
            Description = p.Description,
            DefaultSessionsCount = p.DefaultSessionsCount,
            Type = p.Type.ToString(),
            Active = p.Active,
            ActiveStudentsCount = activeStudentsCount,
            CreatedAt = p.CreatedAt
        };
    }
}
