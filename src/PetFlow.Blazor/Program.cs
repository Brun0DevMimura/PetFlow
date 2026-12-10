using Blazored.LocalStorage;
using Microsoft.AspNetCore.Components.Authorization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using PetFlow.Blazor;
using PetFlow.Blazor.Auth;
using PetFlow.Blazor.Services;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

// Add LocalStorage first, as it's needed by AuthorizationMessageHandler
builder.Services.AddBlazoredLocalStorage();

// Register AuthorizationMessageHandler
builder.Services.AddTransient<AuthorizationMessageHandler>();

// Configure HttpClient with API base URL and authorization handler
var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? builder.HostEnvironment.BaseAddress;
builder.Services.AddScoped(sp =>
{
    var handler = sp.GetRequiredService<AuthorizationMessageHandler>();
    handler.InnerHandler = new HttpClientHandler();
    
    // Prevent crash if ApiBaseUrl is still the placeholder (e.g. running locally without replacement)
    if (apiBaseUrl == "__API_BASE_URL__")
    {
        apiBaseUrl = builder.HostEnvironment.BaseAddress; // Fallback to safe localhost for initialization
        Console.WriteLine("Warning: ApiBaseUrl placeholder detected. Falling back to host address.");
    }
    
    if (!Uri.TryCreate(apiBaseUrl, UriKind.Absolute, out var uri))
    {
        Console.WriteLine($"Error: Invalid API URL '{apiBaseUrl}'. Falling back to host address.");
        uri = new Uri(builder.HostEnvironment.BaseAddress);
    }

    return new HttpClient(handler) 
    { 
        BaseAddress = uri,
        Timeout = TimeSpan.FromSeconds(150)
    };
});

builder.Services.AddAuthorizationCore();
builder.Services.AddScoped<AuthenticationStateProvider, CustomAuthenticationStateProvider>();
builder.Services.AddScoped<IAuthService, AuthService>();
builder.Services.AddScoped<IPatientService, PatientService>();
builder.Services.AddScoped<IAppointmentService, AppointmentService>();
builder.Services.AddScoped<IEvolutionService, EvolutionService>();
builder.Services.AddSingleton<ISnackbar, SnackbarService>();
builder.Services.AddSingleton<INavigationService, NavigationService>();
builder.Services.AddScoped<ICepService, CepService>();
builder.Services.AddScoped<ICid10Service, Cid10Service>();
builder.Services.AddScoped<IPatientImportService, PatientImportService>();
builder.Services.AddScoped<IScheduleService, ScheduleService>();
builder.Services.AddScoped<IBrazilHolidayService, BrazilHolidayService>();
builder.Services.AddScoped<IPlanService, PlanService>();
builder.Services.AddScoped<IProductService, ProductService>();
builder.Services.AddScoped<IOperationsService, OperationsService>();
builder.Services.AddScoped<ICopilotClientService, CopilotClientService>();
builder.Services.AddScoped<SecretarIAFlowEngine>();
builder.Services.AddScoped<IAppNotificationsClientService, AppNotificationsClientService>();
builder.Services.AddScoped<ClientCacheService>();
builder.Services.AddScoped<IMessageTemplateService, MessageTemplateService>();
builder.Services.AddScoped<IAnamnesisService, AnamnesisService>();
builder.Services.AddScoped<IPaymentService, PaymentService>();
builder.Services.AddScoped<IDashboardService, DashboardService>();
builder.Services.AddScoped<ClientSettingsService>();
builder.Services.AddScoped<IntegrationService>();

// Register VersionCheckService with its own HttpClient instance
builder.Services.AddScoped<VersionCheckService>(sp => {
    return new VersionCheckService(new HttpClient { BaseAddress = new Uri(builder.HostEnvironment.BaseAddress) });
});

await builder.Build().RunAsync();
