using Microsoft.EntityFrameworkCore;
using System.Threading;
using System.Threading.Tasks;
using PetFlow.Domain.Entities;

namespace PetFlow.Application.Interfaces
{
    public interface IPetFlowDbContext
    {
        DbSet<Patient> Patients { get; set; }
        DbSet<Appointment> Appointments { get; set; }
        DbSet<Evolution> Evolutions { get; set; }
        DbSet<Plan> Plans { get; set; }
        DbSet<PatientPlan> PatientPlans { get; set; }
        DbSet<Payment> Payments { get; set; }
        DbSet<Product> Products { get; set; }
        DbSet<LgpdConsent> LgpdConsents { get; set; }
        DbSet<PatientContract> PatientContracts { get; set; }
        DbSet<ContractTemplate> ContractTemplates { get; set; }
        DbSet<BugReport> BugReports { get; set; }
        DbSet<StudioEvent> StudioEvents { get; set; }
        DbSet<EventRegistration> EventRegistrations { get; set; }
        DbSet<PartnerClinic> PartnerClinics { get; set; }
        DbSet<ServiceType> ServiceTypes { get; set; }
        DbSet<AiUsageLog> AiUsageLogs { get; set; }
        DbSet<AppNotification> AppNotifications { get; set; }
        DbSet<NotificationPreference> NotificationPreferences { get; set; }
        DbSet<BlockedDate> BlockedDates { get; set; }
        DbSet<MessageTemplate> MessageTemplates { get; set; }
        DbSet<UserIntegration> UserIntegrations { get; set; }
        DbSet<Tenant> Tenants { get; set; }
        DbSet<ApplicationUser> Users { get; set; } 
        DbSet<AuditLog> AuditLogs { get; set; }
        DbSet<SystemNotification> SystemNotifications { get; set; }
        DbSet<SystemNotificationAcknowledgment> SystemNotificationAcknowledgments { get; set; }
        DbSet<SystemExceptionLog> SystemExceptionLogs { get; set; }

        // Domínio PetShop (Fase 1)
        DbSet<Owner> Owners { get; set; }
        DbSet<Pet> Pets { get; set; }
        DbSet<PetBreed> PetBreeds { get; set; }
        DbSet<ServiceCatalog> ServiceCatalogs { get; set; }
        DbSet<PetAppointment> PetAppointments { get; set; }
        DbSet<PetAppointmentItem> PetAppointmentItems { get; set; }
        DbSet<PetPlan> PetPlans { get; set; }
        DbSet<PetPlanSubscription> PetPlanSubscriptions { get; set; }
        DbSet<PetObservation> PetObservations { get; set; }
        DbSet<VaccinationRecord> VaccinationRecords { get; set; }
        
        Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
        Microsoft.EntityFrameworkCore.ChangeTracking.EntityEntry Entry(object entity);
    }
}
