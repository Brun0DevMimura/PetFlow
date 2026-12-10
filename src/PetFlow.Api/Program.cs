using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi.Models;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;
using System.Text;
using System.Security.Claims;
using System.Threading.RateLimiting;
using FluentValidation;
using Serilog;
using PetFlow.Application.Validators.Patients;

var builder = WebApplication.CreateBuilder(args);

// DEP-04: Observabilidade Estruturada com Serilog (Console + Arquivo diário)
Log.Logger = new LoggerConfiguration()
    .MinimumLevel.Information()
    .MinimumLevel.Override("Microsoft.AspNetCore", Serilog.Events.LogEventLevel.Warning)
    .MinimumLevel.Override("Microsoft.EntityFrameworkCore", Serilog.Events.LogEventLevel.Warning)
    .Enrich.FromLogContext()
    .WriteTo.Console()
    .WriteTo.File("logs/petflow-.log", rollingInterval: RollingInterval.Day, retainedFileCountLimit: 14)
    .CreateLogger();

builder.Host.UseSerilog();

// Add services to the container.
builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new PetFlow.Shared.Utils.DateTimeJsonConverter());
        options.JsonSerializerOptions.Converters.Add(new PetFlow.Shared.Utils.NullableDateTimeJsonConverter());
    });
builder.Services.AddEndpointsApiExplorer();

// Configure Swagger to support JWT
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "PetFlow API", Version = "v1" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Authorization: Bearer {token}\"",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.ApiKey,
        Scheme = "Bearer"
    });
    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference
                {
                    Type = ReferenceType.SecurityScheme,
                    Id = "Bearer"
                }
            },
            new string[] {}
        }
    });
});

// Database
var databaseProvider = builder.Configuration["DatabaseProvider"];

builder.Services.AddDbContext<PetFlowDbContext>(options =>
{
    if (databaseProvider == "MySql")
    {
        var connectionString = builder.Configuration.GetConnectionString("MySqlConnection");
        if (!string.IsNullOrEmpty(connectionString) && !connectionString.Contains("AllowPublicKeyRetrieval", StringComparison.OrdinalIgnoreCase))
        {
            connectionString = connectionString.TrimEnd(';') + ";AllowPublicKeyRetrieval=True;";
        }
        options.UseMySql(connectionString, ServerVersion.AutoDetect(connectionString), 
            mySqlOptions => mySqlOptions.CommandTimeout(180));
    }
    else
    {
        var connectionString = builder.Configuration.GetConnectionString("SqlServerConnection");
        options.UseSqlServer(connectionString, 
            sqlOptions => sqlOptions.CommandTimeout(180));
    }
});

builder.Services.AddScoped<PetFlow.Application.Interfaces.IPetFlowDbContext>(provider => 
    provider.GetRequiredService<PetFlowDbContext>());

builder.Services.AddOptions();
// builder.Services.AddHttpClient<IResend, ResendClient>(...);
builder.Services.AddHttpClient();
// builder.Services.Configure<ResendClientOptions>(...);
// builder.Services.AddTransient<IResend, ResendClient>();

builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped<PetFlow.Application.Interfaces.ICurrentUserService, PetFlow.Infrastructure.Services.CurrentUserService>();

builder.Services.AddScoped<PetFlow.Application.Interfaces.IEmailService, PetFlow.Infrastructure.Services.EmailService>();
builder.Services.AddScoped<PetFlow.Application.Interfaces.IGoogleCalendarService, PetFlow.Infrastructure.Services.GoogleCalendarService>();
builder.Services.AddScoped<PetFlow.Application.Interfaces.IAppointmentService, PetFlow.Infrastructure.Services.AppointmentService>();
builder.Services.AddScoped<PetFlow.Application.Interfaces.IPatientService, PetFlow.Infrastructure.Services.PatientService>();
builder.Services.AddScoped<PetFlow.Application.Interfaces.IScheduleService, PetFlow.Infrastructure.Services.ScheduleService>();
builder.Services.AddScoped<PetFlow.Application.Interfaces.IEvolutionService, PetFlow.Infrastructure.Services.EvolutionService>();
builder.Services.AddScoped<PetFlow.Application.Interfaces.IPlanService, PetFlow.Infrastructure.Services.PlanService>();
builder.Services.AddScoped<PetFlow.Application.Interfaces.IPaymentService, PetFlow.Infrastructure.Services.PaymentService>();
builder.Services.AddScoped<PetFlow.Application.Interfaces.IMessageTemplateService, PetFlow.Infrastructure.Services.MessageTemplateService>();
builder.Services.AddScoped<PetFlow.Application.Interfaces.IAuditLogService, PetFlow.Infrastructure.Services.AuditLogService>();
builder.Services.AddScoped<PetFlow.Application.Interfaces.IDashboardService, PetFlow.Infrastructure.Services.DashboardService>();
builder.Services.AddScoped<PetFlow.Application.Interfaces.ICopilotService, PetFlow.Infrastructure.Services.MeufisioCopilotService>();
builder.Services.AddScoped<PetFlow.Infrastructure.Services.ITelegramAlertService, PetFlow.Infrastructure.Services.TelegramAlertService>();
builder.Services.AddScoped<PetFlow.Infrastructure.Services.IBirthdayNotificationRunner, PetFlow.Infrastructure.Services.BirthdayNotificationRunner>();

// NOTIF-01: SignalR para Notificações em Tempo Real
builder.Services.AddSignalR();

// DEP-03: Health Checks
builder.Services.AddHealthChecks();

// INT-08: Cache de Performance (Redis plug-and-play com fallback automático para DistributedMemoryCache)
builder.Services.AddMemoryCache();
var redisConn = builder.Configuration["Redis:ConnectionString"] ?? Environment.GetEnvironmentVariable("REDIS_CONNECTION_STRING");
if (!string.IsNullOrWhiteSpace(redisConn))
{
    builder.Services.AddStackExchangeRedisCache(options =>
    {
        options.Configuration = redisConn;
        options.InstanceName = "meufisio:";
    });
}
else
{
    builder.Services.AddDistributedMemoryCache();
}

// Background Services
builder.Services.AddHostedService<PetFlow.Infrastructure.BackgroundServices.AppointmentStatusSweepService>();
builder.Services.AddHostedService<PetFlow.Infrastructure.BackgroundServices.AuditLogCleanupService>();
if (!builder.Environment.IsEnvironment("Testing"))
{
    builder.Services.AddHostedService<PetFlow.Infrastructure.Services.HealthMonitorBackgroundService>();
    builder.Services.AddHostedService<PetFlow.Infrastructure.Services.BirthdayNotificationBackgroundService>();
}

// Validators
builder.Services.AddValidatorsFromAssemblyContaining<CreatePatientValidator>();

// MediatR
// MediatR removed (using Service Pattern instead)

// CORS - Force Allow All for Debugging
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowBlazor", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyHeader()
              .AllowAnyMethod();
    });
});

// Rate Limiting (SEC-02: Proteção contra Força Bruta e DoS)
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.OnRejected = async (context, cancellationToken) =>
    {
        context.HttpContext.Response.ContentType = "application/json";
        await context.HttpContext.Response.WriteAsync(
            "{\"message\":\"Muitas requisições em sequência. Aguarde um instante e tente novamente.\"}",
            cancellationToken);
    };

    var isTesting = builder.Environment.IsEnvironment("Testing");

    options.AddPolicy("auth", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = isTesting ? 500 : 15,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));

    options.AddPolicy("public", httpContext =>
        RateLimitPartition.GetFixedWindowLimiter(
            partitionKey: httpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            factory: _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = isTesting ? 500 : 30,
                Window = TimeSpan.FromMinutes(1),
                QueueProcessingOrder = QueueProcessingOrder.OldestFirst,
                QueueLimit = 0
            }));
});

// Identity
builder.Services.AddIdentity<ApplicationUser, IdentityRole>(options =>
{
    // Password settings
    options.Password.RequireDigit = false;
    options.Password.RequireLowercase = false;
    options.Password.RequireNonAlphanumeric = false;
    options.Password.RequireUppercase = false;
    options.Password.RequiredLength = 6;

    // Lockout settings (SEC-02: Proteção contra Força Bruta por conta)
    options.Lockout.AllowedForNewUsers = true;
    options.Lockout.MaxFailedAccessAttempts = 5;
    options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);

    // User settings - Allow email as username (contains @ and .)
    options.User.AllowedUserNameCharacters = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789-._@+";
    options.User.RequireUniqueEmail = true;
})
    .AddEntityFrameworkStores<PetFlowDbContext>()
    .AddDefaultTokenProviders();

// JWT Authentication
var jwtSettings = builder.Configuration.GetSection("Jwt");
var key = Encoding.ASCII.GetBytes(jwtSettings["Key"]!);

builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
})
.AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(key),
        ValidateIssuer = true,
        ValidateAudience = true,
        ValidIssuer = jwtSettings["Issuer"],
        ValidAudience = jwtSettings["Audience"],
        RoleClaimType = ClaimTypes.Role,
        NameClaimType = ClaimTypes.Name
    };
    options.Events = new JwtBearerEvents
    {
        OnAuthenticationFailed = context =>
        {
            Console.WriteLine($"[AUTH FAIL] {context.Exception.Message}");
            return Task.CompletedTask;
        },
        OnTokenValidated = context =>
        {
            // Optional: log successful auth
            return Task.CompletedTask;
        }
    };
});

var app = builder.Build();

// Configure the HTTP request pipeline.
app.UseCors("AllowBlazor");

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

// Diagnostic Endpoint (NO AUTH REQUIRED)
app.MapGet("/api/test/ping", () => 
    Results.Ok(new { Status = "Alive", Environment = app.Environment.EnvironmentName, Time = DateTime.Now }));

// Apply migrations (skip in Testing environment)
if (!app.Environment.IsEnvironment("Testing"))
{
    using (var scope = app.Services.CreateScope())
    {
        var services = scope.ServiceProvider;
        try 
        {
            var context = services.GetRequiredService<PetFlowDbContext>();
            Console.WriteLine("[DB] Iniciando Migrations...");
            context.Database.Migrate(); 
            Console.WriteLine("[DB] Migrations concluídas com sucesso.");

            // Seeding
            var userManager = services.GetRequiredService<UserManager<ApplicationUser>>();
            var roleManager = services.GetRequiredService<RoleManager<IdentityRole>>();
            
            Console.WriteLine("[DB] Iniciando Seeding Essencial...");
            await DbSeeder.SeedEssentialAsync(context, userManager, roleManager);
            Console.WriteLine("[DB] Seeding Essencial concluído.");

            if (app.Environment.IsDevelopment())
            {
                 Console.WriteLine("[DB] Iniciando Seeding de Exemplo...");
                 await DbSeeder.SeedSampleDataAsync(context);
                 Console.WriteLine("[DB] Seeding de Exemplo concluído.");
            }
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("FATAL ERROR: Falha ao inicializar o banco de dados.");
            Console.Error.WriteLine(ex.ToString());
            throw; // Let the app crash so we know something is wrong
        }
    }
}
app.UseStaticFiles();

// Security Headers (SEC-01 / SEC-09)
app.UseMiddleware<PetFlow.Api.Middleware.SecurityHeadersMiddleware>();

// Rate Limiting (SEC-02)
app.UseRateLimiter();

// Global exception handling & Live Error Tracker (ADM-08)
app.UseMiddleware<PetFlow.Api.Middleware.GlobalExceptionHandlingMiddleware>();

// app.UseHttpsRedirection(); // Disable inside container (Easypanel handles SSL)

app.UseAuthentication();
app.UseMiddleware<PetFlow.Api.Middleware.TokenValidationMiddleware>();
app.UseMiddleware<PetFlow.Api.Middleware.SaaSPaywallMiddleware>();
app.UseAuthorization();

app.MapHealthChecks("/health");
app.MapHub<PetFlow.Api.Hubs.NotificationsHub>("/hubs/notifications");
app.MapControllers();

app.Run();

public partial class Program { }
