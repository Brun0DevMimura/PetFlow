using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using PetFlow.Domain.Entities;

namespace PetFlow.Infrastructure.Data
{
    public static class DbSeeder
    {
        public static async Task SeedEssentialAsync(PetFlowDbContext context, UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            // 0. Seed Roles (inclui SupportAdmin para equipe de suporte SaaS - Sprint P3)
            string[] roles = { "SuperAdmin", "SupportAdmin", "Admin", "Professional", "Secretary", "Profissional", "Secretária" };
            foreach (var roleName in roles)
            {
                if (!await roleManager.RoleExistsAsync(roleName))
                {
                    await roleManager.CreateAsync(new IdentityRole(roleName));
                }
            }

            // 0.5. Seed Raças de Pets PT-BR (Tabela global)
            await PetBreedSeeder.SeedAsync(context);

            // 1. Seed Default Tenant
            var defaultTenant = context.Tenants.FirstOrDefault(t => t.Name == "PetFlow Principal");
            if (defaultTenant == null)
            {
                defaultTenant = new Tenant
                {
                    Name = "PetFlow Principal",
                    Document = "00.000.000/0001-00",
                    Active = true,
                    TimeZoneId = "America/Sao_Paulo"
                };
                context.Tenants.Add(defaultTenant);
                await context.SaveChangesAsync();
            }

            // Backfill TimeZoneId for existing tenants if empty
            var emptyTzTenants = await context.Tenants.IgnoreQueryFilters()
                .Where(t => string.IsNullOrEmpty(t.TimeZoneId))
                .ToListAsync();
            if (emptyTzTenants.Any())
            {
                foreach (var t in emptyTzTenants)
                {
                    t.TimeZoneId = "America/Sao_Paulo";
                }
                await context.SaveChangesAsync();
            }

            // 1.5. Garantir que todos os usuários existentes possuam NormalizedEmail e NormalizedUserName preenchidos
            var unnormalizedUsers = await userManager.Users
                .Where(u => u.NormalizedEmail == null || u.NormalizedUserName == null)
                .ToListAsync();
            foreach (var u in unnormalizedUsers)
            {
                await userManager.UpdateNormalizedEmailAsync(u);
                await userManager.UpdateNormalizedUserNameAsync(u);
            }

            // 2. Seed SuperAdmin User via variáveis de ambiente (SUPERADMIN_EMAIL / SUPERADMIN_PASSWORD)
            var defaultEmail = Environment.GetEnvironmentVariable("SUPERADMIN_EMAIL");
            if (string.IsNullOrWhiteSpace(defaultEmail))
                defaultEmail = "admin@petflow.com";

            var defaultPassword = Environment.GetEnvironmentVariable("SUPERADMIN_PASSWORD");
            if (string.IsNullOrWhiteSpace(defaultPassword))
                defaultPassword = "Admin@123";

            var forcePasswordReset = string.Equals(
                Environment.GetEnvironmentVariable("SUPERADMIN_FORCE_RESET"),
                "true",
                StringComparison.OrdinalIgnoreCase);

            var user = await userManager.FindByEmailAsync(defaultEmail)
                       ?? await userManager.FindByNameAsync(defaultEmail)
                       ?? await userManager.Users.FirstOrDefaultAsync(u => u.Email == defaultEmail || u.UserName == defaultEmail);

            if (user == null)
            {
                var defaultUser = new ApplicationUser
                {
                    UserName = defaultEmail,
                    Email = defaultEmail,
                    FullName = "Administrador do Sistema",
                    EmailConfirmed = true,
                    PhoneNumber = "(11) 99999-9999",
                    PhoneNumberConfirmed = true,
                    TenantId = null
                };

                var createResult = await userManager.CreateAsync(defaultUser, defaultPassword);
                if (createResult.Succeeded)
                {
                    await userManager.AddToRoleAsync(defaultUser, "SuperAdmin");
                }
            }
            else
            {
                if (!user.EmailConfirmed)
                {
                    user.EmailConfirmed = true;
                    await userManager.UpdateAsync(user);
                }

                if (string.IsNullOrEmpty(user.PasswordHash))
                {
                    await userManager.AddPasswordAsync(user, defaultPassword);
                }
                else if (forcePasswordReset && !await userManager.CheckPasswordAsync(user, defaultPassword))
                {
                    var resetToken = await userManager.GeneratePasswordResetTokenAsync(user);
                    await userManager.ResetPasswordAsync(user, resetToken, defaultPassword);
                }

                if (!await userManager.IsInRoleAsync(user, "Admin"))
                {
                    await userManager.AddToRoleAsync(user, "Admin");
                }
                if (!await userManager.IsInRoleAsync(user, "SuperAdmin"))
                {
                    await userManager.AddToRoleAsync(user, "SuperAdmin");
                }
            }

            await SeedDefaultPlansAsync(context);
            await SeedAnamnesisAsync(context);
        }

        public static async Task SeedSampleDataAsync(PetFlowDbContext context)
        {
            var defaultTenant = context.Tenants.First(t => t.Name == "PetFlow Principal");

            // 3. See if we need to seed patients (only if none exist for this tenant)
            if (!context.Patients.IgnoreQueryFilters().Any(p => p.TenantId == defaultTenant.Id))
            {
                var patients = new List<Patient>
                {
                    new Patient { TenantId = defaultTenant.Id, FullName = "Ana Costa", Email = "ana.costa@email.com", Phone = "(11) 98888-1111", Active = true, CreatedAt = DateTime.UtcNow },
                    new Patient { TenantId = defaultTenant.Id, FullName = "Bruno Silva", Email = "bruno.silva@email.com", Phone = "(11) 98888-2222", Active = true, CreatedAt = DateTime.UtcNow },
                    new Patient { TenantId = defaultTenant.Id, FullName = "Carla Dias", Email = "carla.dias@email.com", Phone = "(11) 98888-3333", Active = true, CreatedAt = DateTime.UtcNow },
                    new Patient { TenantId = defaultTenant.Id, FullName = "Daniel Souza", Email = "daniel.souza@email.com", Phone = "(11) 98888-4444", Active = true, CreatedAt = DateTime.UtcNow },
                    new Patient { TenantId = defaultTenant.Id, FullName = "Elena Rocha", Email = "elena.rocha@email.com", Phone = "(11) 98888-5555", Active = true, CreatedAt = DateTime.UtcNow },
                    new Patient { TenantId = defaultTenant.Id, FullName = "Felipe Mota", Email = "felipe.mota@email.com", Phone = "(11) 98888-6666", Active = false, CreatedAt = DateTime.UtcNow.AddMonths(-2) },
                    new Patient { TenantId = defaultTenant.Id, FullName = "Gabriela Lima", Email = "gabriela.lima@email.com", Phone = "(11) 98888-7777", Active = true, CreatedAt = DateTime.UtcNow },
                    new Patient { TenantId = defaultTenant.Id, FullName = "Hugo Alves", Email = "hugo.alves@email.com", Phone = "(11) 98888-8888", Active = true, CreatedAt = DateTime.UtcNow },
                    new Patient { TenantId = defaultTenant.Id, FullName = "Igor Santos", Email = "igor.santos@email.com", Phone = "(11) 98888-9999", Active = true, CreatedAt = DateTime.UtcNow },
                    new Patient { TenantId = defaultTenant.Id, FullName = "Julia Ferreira", Email = "julia.ferreira@email.com", Phone = "(11) 97777-0000", Active = true, CreatedAt = DateTime.UtcNow },
                    new Patient { TenantId = defaultTenant.Id, FullName = "Lucas Martins", Email = "lucas.martins@email.com", Phone = "(11) 97777-1111", Active = true, CreatedAt = DateTime.UtcNow },
                    new Patient { TenantId = defaultTenant.Id, FullName = "Mariana Oliveira", Email = "mariana.oliveira@email.com", Phone = "(11) 97777-2222", Active = true, CreatedAt = DateTime.UtcNow }
                };

                context.Patients.AddRange(patients);
                await context.SaveChangesAsync();

                // 4. Seed Appointments
                var appointments = new List<Appointment>();
                var rnd = new Random();
                var today = DateTime.Today;

                foreach (var patient in patients)
                {
                    int count = rnd.Next(3, 6);
                    for (int i = 0; i < count; i++)
                    {
                        int dayOffset = rnd.Next(-10, 15);
                        var date = today.AddDays(dayOffset);
                        int hour = rnd.Next(8, 19);
                        var start = date.AddHours(hour);
                        var end = start.AddHours(1);

                        AppointmentStatus status;
                        if (dayOffset < 0) status = AppointmentStatus.Completed;
                        else if (dayOffset == 0) status = AppointmentStatus.Confirmed;
                        else status = AppointmentStatus.Scheduled;

                        if (rnd.Next(0, 10) > 8) status = AppointmentStatus.Canceled;

                        appointments.Add(new Appointment
                        {
                            TenantId = defaultTenant.Id,
                            PatientId = patient.Id,
                            Start = start,
                            End = end,
                            Status = status,
                            Notes = "Agendamento gerado automaticamente."
                        });
                    }
                }

                context.Appointments.AddRange(appointments);
                await context.SaveChangesAsync();


                // 6. Seed Evolutions
                var evolutions = new List<Evolution>();
                foreach (var patient in patients.Take(5))
                {
                    evolutions.Add(new Evolution 
                    { 
                        TenantId = defaultTenant.Id,
                        PatientId = patient.Id, 
                        Date = today.AddDays(-5), 
                        Content = "Paciente relatou dores na região lombar. Realizados exercícios de fortalecimento e alongamento." 
                    });
                    
                    evolutions.Add(new Evolution 
                    { 
                        TenantId = defaultTenant.Id,
                        PatientId = patient.Id, 
                        Date = today.AddDays(-2), 
                        Content = "Melhora significativa das dores. Mantida a série de exercícios, com aumento de carga progressiva." 
                    });
                }
                context.Evolutions.AddRange(evolutions);
                await context.SaveChangesAsync();
            }
        }

        private static async Task SeedDefaultPlansAsync(PetFlowDbContext context)
        {
            var allTenants = await context.Tenants.IgnoreQueryFilters().AsNoTracking().ToListAsync();
            var existingPlanTenantIds = await context.Plans.IgnoreQueryFilters().AsNoTracking()
                .Select(p => p.TenantId)
                .Distinct()
                .ToListAsync();

            Console.WriteLine($"[Seeder] Verificando planos para {allTenants.Count} tenants. {existingPlanTenantIds.Count} já possuem planos.");

            foreach (var tenant in allTenants)
            {
                if (!existingPlanTenantIds.Contains(tenant.Id))
                {
                    Console.WriteLine($"[Seeder] Semeando planos padrão para o tenant: {tenant.Name} ({tenant.Id})");
                    var plans = new List<Plan>
                    {
                        new Plan 
                        { 
                            Id = Guid.NewGuid(),
                            TenantId = tenant.Id,
                            Name = "Plano Mensal", 
                            Price = 200.00m, 
                            Description = "4 sessões por mês",
                            Active = true 
                        },
                        new Plan 
                        { 
                            Id = Guid.NewGuid(),
                            TenantId = tenant.Id,
                            Name = "Plano Trimestral", 
                            Price = 540.00m, 
                            Description = "12 sessões (3 meses)",
                            Active = true 
                        },
                        new Plan 
                        { 
                            Id = Guid.NewGuid(),
                            TenantId = tenant.Id,
                            Name = "Plano Semestral", 
                            Price = 1000.00m, 
                            Description = "24 sessões (6 meses)",
                            Active = true 
                        }
                    };
                    context.Plans.AddRange(plans);
                }
            }
            await context.SaveChangesAsync();
        }
        private static async Task SeedAnamnesisAsync(PetFlowDbContext context)
        {
            var allTenants = await context.Tenants.IgnoreQueryFilters().AsNoTracking().ToListAsync();
            
            // Get counts of questions per tenant in a single query
            var questionCounts = await context.AnamnesisQuestions.IgnoreQueryFilters()
                .GroupBy(q => q.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count);

            foreach (var tenant in allTenants)
            {
                bool hasQuestions = questionCounts.TryGetValue(tenant.Id, out int count) && count >= 10;
                
                if (!hasQuestions)
                {
                    // If some questions exist but not enough, clear them first (only for this tenant)
                    if (questionCounts.ContainsKey(tenant.Id))
                    {
                        var oldQuestions = await context.AnamnesisQuestions.IgnoreQueryFilters()
                            .Where(q => q.TenantId == tenant.Id)
                            .ToListAsync();
                        context.AnamnesisQuestions.RemoveRange(oldQuestions);
                        await context.SaveChangesAsync();
                    }

                    var questions = new List<AnamnesisQuestion>
                    {
                        // 1. Dados Pessoais
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Nome completo:", Type = QuestionType.ShortText, IsRequired = true, DisplayOrder = 1 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Data de nascimento:", Type = QuestionType.Date, IsRequired = true, DisplayOrder = 2 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Gênero com o qual se identifica:", Type = QuestionType.ShortText, IsRequired = false, DisplayOrder = 3 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Telefone para contato:", Type = QuestionType.ShortText, IsRequired = true, DisplayOrder = 4 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "E-mail:", Type = QuestionType.ShortText, IsRequired = false, DisplayOrder = 5 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Profissão / Atividade principal:", Type = QuestionType.ShortText, IsRequired = false, DisplayOrder = 6 },

                        // 2. Motivo da Consulta
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "O que te trouxe até aqui hoje? (Queixa Principal)", Type = QuestionType.LongText, IsRequired = true, DisplayOrder = 7 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Há quanto tempo você vem sentindo isso?", Type = QuestionType.ShortText, IsRequired = false, DisplayOrder = 8 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "O que você espera alcançar com este atendimento?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 9 },

                        // 3. Saúde Física
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Você tem algum diagnóstico médico atual (ex: hipertensão, diabetes, asma, etc.)?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 10 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Faz uso contínuo de medicamentos? Quais?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 11 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Já passou por cirurgias? Quais e quando?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 12 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Tem alergias (medicamentosas, alimentares, ambientais)?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 13 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Como está seu sono? (Dificuldade para dormir, cansaço, insônia, etc.)", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 14 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Como está seu apetite e digestão?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 15 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Pratica atividade física? Qual tipo e frequência?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 16 },

                        // 4. Saúde Mental e Emocional
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Já fez terapia antes? Por quanto tempo e com qual abordagem?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 17 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Já recebeu diagnóstico psiquiátrico (ex: ansiedade, depressão, TDAH, etc.)?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 18 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Faz ou já fez uso de medicação psiquiátrica?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 19 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Costuma sentir ansiedade intensa, pânico ou pensamentos obsessivos?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 20 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Já teve pensamentos de desistência da vida ou ideação suicida?", Type = QuestionType.LongText, IsRequired = true, DisplayOrder = 21 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Como você costuma lidar com situações de estresse ou frustração?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 22 },

                        // 5. Histórico Familiar
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Há casos na família de doenças crônicas ou transtornos mentais?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 23 },

                        // 6. Estilo de Vida
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Fuma ou já fumou? Quantos cigarros/dia?", Type = QuestionType.ShortText, IsRequired = false, DisplayOrder = 24 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Consume bebidas alcoólicas? Com que frequência?", Type = QuestionType.ShortText, IsRequired = false, DisplayOrder = 25 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Usa outras substâncias (cannabis, estimulantes, etc.)?", Type = QuestionType.ShortText, IsRequired = false, DisplayOrder = 26 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Como é sua alimentação no dia a dia?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 27 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Passa muito tempo em frente a telas?", Type = QuestionType.ShortText, IsRequired = false, DisplayOrder = 28 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Tem momentos de lazer ou contato com a natureza?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 29 },

                        // 7. Relacionamentos
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Como é sua relação com familiares, parceiros e amigos?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 30 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Está em um relacionamento? Como avalia essa relação?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 31 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Tem filhos? Como é sua rotina com eles?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 32 },
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Sente-se apoiado(a) emocionalmente por alguém?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 33 },

                        // 8. Trabalho
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Como é seu ambiente de trabalho? Sente-se exausto(a)?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 34 },

                        // 9. Eventos Recentes
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "Ocorreram mudanças importantes no último ano (luto, separação, etc.)?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 35 },

                        // 10. Metas
                        new AnamnesisQuestion { Id = Guid.NewGuid(), TenantId = tenant.Id, Text = "O que você gostaria de mudar na sua vida hoje? Quais seus maiores sonhos?", Type = QuestionType.LongText, IsRequired = false, DisplayOrder = 36 }
                    };
                    context.AnamnesisQuestions.AddRange(questions);
                    await context.SaveChangesAsync();
                }
            }
        }
    }
}
