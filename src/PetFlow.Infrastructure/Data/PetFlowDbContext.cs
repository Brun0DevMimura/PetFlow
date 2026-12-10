using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using System;
using PetFlow.Domain.Entities;

using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Linq;
using PetFlow.Application.Interfaces;

namespace PetFlow.Infrastructure.Data
{
    public class PetFlowDbContext : IdentityDbContext<ApplicationUser>, IPetFlowDbContext
    {
        private readonly ICurrentUserService _currentUserService;

        public PetFlowDbContext(
            DbContextOptions<PetFlowDbContext> options,
            ICurrentUserService currentUserService) : base(options)
        {
            _currentUserService = currentUserService;
        }

        public DbSet<Tenant> Tenants { get; set; } = null!;
        public DbSet<Patient> Patients { get; set; } = null!;
        public DbSet<Appointment> Appointments { get; set; } = null!;
        public DbSet<Evolution> Evolutions { get; set; } = null!;
        public DbSet<Plan> Plans { get; set; } = null!;
        public DbSet<PatientPlan> PatientPlans { get; set; } = null!;
        public DbSet<Payment> Payments { get; set; } = null!;
        public DbSet<Product> Products { get; set; } = null!;
        public DbSet<LgpdConsent> LgpdConsents { get; set; } = null!;
        public DbSet<PatientContract> PatientContracts { get; set; } = null!;
        public DbSet<ContractTemplate> ContractTemplates { get; set; } = null!;
        public DbSet<BugReport> BugReports { get; set; } = null!;
        public DbSet<StudioEvent> StudioEvents { get; set; } = null!;
        public DbSet<EventRegistration> EventRegistrations { get; set; } = null!;
        public DbSet<PartnerClinic> PartnerClinics { get; set; } = null!;
        public DbSet<ServiceType> ServiceTypes { get; set; } = null!;
        public DbSet<AiUsageLog> AiUsageLogs { get; set; } = null!;
        public DbSet<AppNotification> AppNotifications { get; set; } = null!;
        public DbSet<NotificationPreference> NotificationPreferences { get; set; } = null!;
        public DbSet<BlockedDate> BlockedDates { get; set; } = null!;
        public DbSet<MessageTemplate> MessageTemplates { get; set; } = null!;
        public DbSet<UserIntegration> UserIntegrations { get; set; } = null!;
        public DbSet<AnamnesisQuestion> AnamnesisQuestions { get; set; } = null!;
        public DbSet<AnamnesisResponse> AnamnesisResponses { get; set; } = null!;
        public DbSet<AnamnesisToken> AnamnesisTokens { get; set; } = null!;
        public DbSet<AuditLog> AuditLogs { get; set; } = null!;
        public DbSet<SystemNotification> SystemNotifications { get; set; } = null!;
        public DbSet<SystemNotificationAcknowledgment> SystemNotificationAcknowledgments { get; set; } = null!;
        public DbSet<SystemExceptionLog> SystemExceptionLogs { get; set; } = null!;

        // Domínio PetShop (Fase 1)
        public DbSet<Owner> Owners { get; set; } = null!;
        public DbSet<Pet> Pets { get; set; } = null!;
        public DbSet<PetBreed> PetBreeds { get; set; } = null!;
        public DbSet<ServiceCatalog> ServiceCatalogs { get; set; } = null!;
        public DbSet<PetAppointment> PetAppointments { get; set; } = null!;
        public DbSet<PetAppointmentItem> PetAppointmentItems { get; set; } = null!;
        public DbSet<PetPlan> PetPlans { get; set; } = null!;
        public DbSet<PetPlanSubscription> PetPlanSubscriptions { get; set; } = null!;
        public DbSet<PetObservation> PetObservations { get; set; } = null!;
        public DbSet<VaccinationRecord> VaccinationRecords { get; set; } = null!;

        public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            var tenantId = _currentUserService.TenantId;
            var isSuperAdmin = _currentUserService.IsSuperAdmin;

            foreach (var entry in ChangeTracker.Entries())
            {
                var entityType = entry.Entity.GetType();
                var tenantIdProp = entityType.GetProperty("TenantId");
                if (tenantIdProp == null || tenantIdProp.PropertyType != typeof(Guid))
                    continue;

                if (entry.State == EntityState.Added)
                {
                    var currentVal = (Guid)tenantIdProp.GetValue(entry.Entity)!;
                    if (currentVal == Guid.Empty)
                    {
                        if (tenantId == Guid.Empty && entityType != typeof(AuditLog) && entityType != typeof(SystemExceptionLog))
                        {
                            // SEC-06: Impede gravação de registro órfão sem tenant ativo (ex: SuperAdmin sem impersonation)
                            throw new UnauthorizedAccessException("Operação de escrita requer um tenant ativo.");
                        }
                        tenantIdProp.SetValue(entry.Entity, tenantId);
                    }
                    else if (!isSuperAdmin && tenantId != Guid.Empty && currentVal != tenantId && entityType != typeof(AuditLog) && entityType != typeof(SystemExceptionLog))
                    {
                        // SEC-05: Impede inserção cruzada (IDOR) em outro tenant
                        throw new UnauthorizedAccessException("Violação de isolamento multi-tenant detectada ao criar registro.");
                    }
                }
                else if (!isSuperAdmin && (entry.State == EntityState.Modified || entry.State == EntityState.Deleted) && tenantId != Guid.Empty)
                {
                    if (entityType == typeof(AuditLog) || entityType == typeof(SystemExceptionLog))
                        continue;

                    var currentVal = (Guid)tenantIdProp.GetValue(entry.Entity)!;
                    var originalVal = entry.OriginalValues["TenantId"] is Guid orig ? orig : currentVal;

                    // SEC-05: Impede alteração/exclusão de registro de outro tenant ou adulteração do TenantId
                    if (originalVal != tenantId || currentVal != tenantId)
                    {
                        throw new UnauthorizedAccessException("Violação de isolamento multi-tenant detectada ao modificar registro.");
                    }
                }
            }

            return await base.SaveChangesAsync(cancellationToken);
        }

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // SuperAdmin e SupportAdmin operam sem vínculo de Tenant (TenantId = null)
            modelBuilder.Entity<ApplicationUser>(entity =>
            {
                entity.HasOne(u => u.Tenant)
                    .WithMany(t => t.Users)
                    .HasForeignKey(u => u.TenantId)
                    .IsRequired(false)
                    .OnDelete(DeleteBehavior.Restrict);
            });

            // Multitenancy & Soft Delete Filters
            modelBuilder.Entity<Patient>().HasQueryFilter(p => p.TenantId == _currentUserService.TenantId && !p.IsDeleted);
            modelBuilder.Entity<Appointment>().HasQueryFilter(a => a.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<Evolution>().HasQueryFilter(e => e.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<UserIntegration>().HasQueryFilter(u => u.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<MessageTemplate>().HasQueryFilter(m => m.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<BlockedDate>().HasQueryFilter(b => b.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<Plan>().HasQueryFilter(p => p.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<PatientPlan>().HasQueryFilter(pp => pp.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<Payment>().HasQueryFilter(p => p.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<Product>().HasQueryFilter(p => p.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<LgpdConsent>().HasQueryFilter(c => c.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<PatientContract>().HasQueryFilter(c => c.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<ContractTemplate>().HasQueryFilter(c => c.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<NotificationPreference>().HasQueryFilter(n => n.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<BugReport>().HasQueryFilter(b => b.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<StudioEvent>().HasQueryFilter(e => e.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<EventRegistration>().HasQueryFilter(r => r.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<PartnerClinic>().HasQueryFilter(pc => pc.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<ServiceType>().HasQueryFilter(st => st.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<AiUsageLog>().HasQueryFilter(ai => ai.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<AppNotification>().HasQueryFilter(n => n.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<AnamnesisQuestion>().HasQueryFilter(aq => aq.TenantId == _currentUserService.TenantId && !aq.IsDeleted);
            modelBuilder.Entity<AnamnesisResponse>().HasQueryFilter(ar => ar.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<AnamnesisToken>().HasQueryFilter(at => at.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<AuditLog>().HasQueryFilter(al => al.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<SystemNotification>().HasQueryFilter(sn => sn.TargetTenantId == null || sn.TargetTenantId == _currentUserService.TenantId);
            modelBuilder.Entity<SystemNotificationAcknowledgment>().HasQueryFilter(sna => sna.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<SystemExceptionLog>().HasQueryFilter(sel => sel.TenantId == null || sel.TenantId == _currentUserService.TenantId);

            // Domínio PetShop — Query Filters Multi-Tenant & Soft Delete
            modelBuilder.Entity<Owner>().HasQueryFilter(o => o.TenantId == _currentUserService.TenantId && !o.IsDeleted);
            modelBuilder.Entity<Pet>().HasQueryFilter(p => p.TenantId == _currentUserService.TenantId && !p.IsDeleted);
            modelBuilder.Entity<ServiceCatalog>().HasQueryFilter(s => s.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<PetAppointment>().HasQueryFilter(a => a.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<PetAppointmentItem>().HasQueryFilter(i => i.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<PetPlan>().HasQueryFilter(p => p.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<PetPlanSubscription>().HasQueryFilter(ps => ps.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<PetObservation>().HasQueryFilter(o => o.TenantId == _currentUserService.TenantId);
            modelBuilder.Entity<VaccinationRecord>().HasQueryFilter(v => v.TenantId == _currentUserService.TenantId);

            // Domínio PetShop — Índices e Relacionamentos
            modelBuilder.Entity<Owner>(entity =>
            {
                entity.HasIndex(e => new { e.TenantId, e.FullName }).HasDatabaseName("IX_Owners_TenantId_FullName");
                entity.HasIndex(e => new { e.TenantId, e.Phone }).HasDatabaseName("IX_Owners_TenantId_Phone");
            });

            modelBuilder.Entity<Pet>(entity =>
            {
                entity.HasIndex(e => new { e.TenantId, e.OwnerId }).HasDatabaseName("IX_Pets_TenantId_OwnerId");
                entity.HasIndex(e => new { e.TenantId, e.Name }).HasDatabaseName("IX_Pets_TenantId_Name");
                entity.HasOne(p => p.Owner).WithMany(o => o.Pets).HasForeignKey(p => p.OwnerId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(p => p.Breed).WithMany().HasForeignKey(p => p.BreedId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<PetBreed>(entity =>
            {
                entity.HasIndex(e => new { e.Species, e.Name }).HasDatabaseName("IX_PetBreeds_Species_Name");
            });

            modelBuilder.Entity<PetAppointment>(entity =>
            {
                entity.HasIndex(e => new { e.TenantId, e.Start }).HasDatabaseName("IX_PetAppointments_TenantId_Start");
                entity.Property(e => e.Start).HasConversion(v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified), v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified));
                entity.Property(e => e.End).HasConversion(v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified), v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified));
                entity.HasOne(a => a.Owner).WithMany(o => o.Appointments).HasForeignKey(a => a.OwnerId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(a => a.Pet).WithMany(p => p.Appointments).HasForeignKey(a => a.PetId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(a => a.PetPlanSubscription).WithMany().HasForeignKey(a => a.PetPlanSubscriptionId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<PetAppointmentItem>(entity =>
            {
                entity.HasOne(i => i.PetAppointment).WithMany(a => a.Items).HasForeignKey(i => i.PetAppointmentId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(i => i.ServiceCatalog).WithMany().HasForeignKey(i => i.ServiceCatalogId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PetPlanSubscription>(entity =>
            {
                entity.HasOne(s => s.Owner).WithMany(o => o.PlanSubscriptions).HasForeignKey(s => s.OwnerId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(s => s.Pet).WithMany(p => p.PlanSubscriptions).HasForeignKey(s => s.PetId).OnDelete(DeleteBehavior.Restrict);
                entity.HasOne(s => s.PetPlan).WithMany().HasForeignKey(s => s.PetPlanId).OnDelete(DeleteBehavior.Restrict);
            });

            modelBuilder.Entity<PetObservation>(entity =>
            {
                entity.HasIndex(e => new { e.TenantId, e.PetId, e.CreatedAt }).HasDatabaseName("IX_PetObservations_Tenant_Pet_Date");
                entity.HasOne(o => o.Pet).WithMany(p => p.Observations).HasForeignKey(o => o.PetId).OnDelete(DeleteBehavior.Cascade);
                entity.HasOne(o => o.PetAppointment).WithMany(a => a.Observations).HasForeignKey(o => o.PetAppointmentId).OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<VaccinationRecord>(entity =>
            {
                entity.HasOne(v => v.Pet).WithMany(p => p.Vaccinations).HasForeignKey(v => v.PetId).OnDelete(DeleteBehavior.Cascade);
            });

            // Índices de Performance de Auditoria (ADM-05)
            modelBuilder.Entity<AuditLog>(entity =>
            {
                entity.HasIndex(e => new { e.TenantId, e.Timestamp })
                      .HasDatabaseName("IX_AuditLogs_TenantId_Timestamp");
                entity.HasIndex(e => new { e.EntityName, e.EntityId })
                      .HasDatabaseName("IX_AuditLogs_EntityName_EntityId");
                entity.HasIndex(e => e.Timestamp)
                      .HasDatabaseName("IX_AuditLogs_Timestamp");
            });

            // Índices de Observabilidade e Erros (ADM-08)
            modelBuilder.Entity<SystemExceptionLog>(entity =>
            {
                entity.HasIndex(e => new { e.TenantId, e.Timestamp })
                      .HasDatabaseName("IX_SystemExceptions_TenantId_Timestamp");
                entity.HasIndex(e => e.Timestamp)
                      .HasDatabaseName("IX_SystemExceptions_Timestamp");
                entity.HasIndex(e => e.IsResolved)
                      .HasDatabaseName("IX_SystemExceptions_IsResolved");
            });

            // Configurar Appointment para preservar horas sem conversão de timezone
            modelBuilder.Entity<Appointment>(entity =>
            {
                entity.Property(e => e.Start)
                    .HasConversion(
                        v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified),
                        v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified));

                entity.Property(e => e.End)
                    .HasConversion(
                        v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified),
                        v => DateTime.SpecifyKind(v, DateTimeKind.Unspecified));

                entity.HasOne(a => a.ServiceType)
                    .WithMany()
                    .HasForeignKey(a => a.ServiceTypeId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            modelBuilder.Entity<Patient>(entity =>
            {
                entity.HasOne(p => p.PartnerClinic)
                    .WithMany()
                    .HasForeignKey(p => p.PartnerClinicId)
                    .OnDelete(DeleteBehavior.SetNull);
            });

            // Índices de Governança de IA (AI-04)
            modelBuilder.Entity<AiUsageLog>(entity =>
            {
                entity.HasIndex(e => new { e.TenantId, e.CreatedAt })
                      .HasDatabaseName("IX_AiUsageLogs_TenantId_CreatedAt");
                entity.Property(e => e.EstimatedCostUsd)
                      .HasPrecision(18, 6);
            });

            // Índices da Central de Notificações (NOTIF-01 / DASH-01)
            modelBuilder.Entity<AppNotification>(entity =>
            {
                entity.HasIndex(e => new { e.TenantId, e.CreatedAt })
                      .HasDatabaseName("IX_AppNotifications_TenantId_CreatedAt");
                entity.HasIndex(e => new { e.TenantId, e.Category, e.PatientId })
                      .HasDatabaseName("IX_AppNotifications_Tenant_Category_Patient");
            });

            // Decimal Precision
            foreach (var property in modelBuilder.Model.GetEntityTypes()
                .SelectMany(t => t.GetProperties())
                .Where(p => (p.ClrType == typeof(decimal) || p.ClrType == typeof(decimal?))
                            && !(p.DeclaringType.ClrType == typeof(AiUsageLog) && p.Name == nameof(AiUsageLog.EstimatedCostUsd))))
            {
                property.SetPrecision(18);
                property.SetScale(2);
            }
        }
    }
}
