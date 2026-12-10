using PetFlow.Shared.DTOs.Plans;

namespace PetFlow.Application.Interfaces
{
    public interface IPlanService
    {
        Task<List<PlanDto>> GetAllAsync(bool includeInactive = false);
        Task<PlanDto?> GetByIdAsync(Guid id);
        Task<Guid> CreateAsync(CreatePlanDto dto);
        Task UpdateAsync(UpdatePlanDto dto);
        Task ToggleStatusAsync(Guid id);
        Task DeleteAsync(Guid id);

        // Patient Plans
        Task<List<PatientPlanDto>> GetPatientPlansAsync(Guid patientId);
        Task<Guid> AddPatientPlanAsync(CreatePatientPlanDto dto);
        Task RemovePatientPlanAsync(Guid patientPlanId);
        Task TogglePatientPlanStatusAsync(Guid patientPlanId);
        Task UpdatePatientPlanAsync(UpdatePatientPlanDto dto);
        Task<Guid> RenewPatientPlanAsync(RenewPatientPlanDto dto);
        Task<RetroactiveSessionsCheckResultDto> CheckRetroactiveSessionsAsync(Guid patientId, DateTime startDate, DateTime? endDate);

        // FIN-05: Alunos vinculados, propagação de reajuste e migração em massa
        Task<List<PlanStudentLinkDto>> GetPlanStudentsAsync(Guid planId);
        Task<int> PropagatePlanAdjustmentAsync(Guid planId, PropagatePlanAdjustmentRequest request);
        Task<int> BulkMigratePlanAsync(BulkMigratePlanRequest request);
    }
}
