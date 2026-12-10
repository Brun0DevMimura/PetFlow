
using Google.Apis.Auth.OAuth2;
using Google.Apis.Auth.OAuth2.Flows;
using Google.Apis.Auth.OAuth2.Responses;
using Google.Apis.Calendar.v3;
using Google.Apis.Calendar.v3.Data;
using Google.Apis.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Integrations;
using System;
using System.Threading;
using System.Threading.Tasks;

namespace PetFlow.Infrastructure.Services
{
    public class GoogleCalendarService : IGoogleCalendarService
    {
        private readonly IConfiguration _configuration;
        private readonly IPetFlowDbContext _context;
        private readonly ILogger<GoogleCalendarService> _logger;

        public GoogleCalendarService(
            IConfiguration configuration,
            IPetFlowDbContext context,
            ILogger<GoogleCalendarService> logger)
        {
            _configuration = configuration;
            _context = context;
            _logger = logger;
        }

        private GoogleAuthorizationCodeFlow GetFlow()
        {
            var clientId = _configuration["Google:ClientId"];
            var clientSecret = _configuration["Google:ClientSecret"];

            if (string.IsNullOrEmpty(clientId) || string.IsNullOrEmpty(clientSecret))
            {
                _logger.LogError("Google OAuth credentials not configured");
                throw new InvalidOperationException("Google OAuth credentials not configured");
            }

            return new GoogleAuthorizationCodeFlow(new GoogleAuthorizationCodeFlow.Initializer
            {
                ClientSecrets = new ClientSecrets
                {
                    ClientId = clientId,
                    ClientSecret = clientSecret
                },
                Scopes = new[] 
                { 
                    CalendarService.Scope.Calendar,
                    "https://www.googleapis.com/auth/userinfo.email",
                    "openid"
                },
                DataStore = null
            });
        }

        public string GetAuthUrl(string redirectUri)
        {
            try
            {
                var flow = GetFlow();
                var authUrl = flow.CreateAuthorizationCodeRequest(redirectUri);
                authUrl.ResponseType = "code";
                
                var url = authUrl.Build().ToString();
                if (!url.Contains("access_type=offline")) url += "&access_type=offline";
                if (!url.Contains("prompt=consent")) url += "&prompt=consent";
                
                return url;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error generating Google auth URL");
                throw;
            }
        }

        public async Task<IntegrationStatusDto> ExchangeCodeForTokenAsync(string userId, string code, string redirectUri)
        {
            try
            {
                var flow = GetFlow();
                var tokenResponse = await flow.ExchangeCodeForTokenAsync(
                    userId,
                    code,
                    redirectUri,
                    CancellationToken.None);

                // Initialize services to interact with Google API immediately
                var credential = new UserCredential(flow, userId, tokenResponse);
                var oauthService = new Google.Apis.Oauth2.v2.Oauth2Service(new BaseClientService.Initializer
                {
                    HttpClientInitializer = credential,
                    ApplicationName = "PetFlow"
                });
                var calendarService = new CalendarService(new BaseClientService.Initializer
                {
                    HttpClientInitializer = credential,
                    ApplicationName = "PetFlow"
                });

                // 1. Fetch User Email
                string? userEmail = null;
                try
                {
                    var userInfo = await oauthService.Userinfo.Get().ExecuteAsync();
                    userEmail = userInfo.Email;
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Could not fetch Google user email for user {UserId}", userId);
                }

                // 2. Discover or Create "PetFlow" Calendar
                string? targetCalendarId = null; // Don't default to primary anymore
                try 
                {
                    // List existing calendars
                    var calListReq = calendarService.CalendarList.List();
                    calListReq.MinAccessRole = CalendarListResource.ListRequest.MinAccessRoleEnum.Writer;
                    var calList = await calListReq.ExecuteAsync();

                    var existingCal = calList.Items.FirstOrDefault(c => c.Summary != null && c.Summary.Equals("PetFlow", StringComparison.OrdinalIgnoreCase));
                    
                    if (existingCal != null)
                    {
                        targetCalendarId = existingCal.Id;
                        _logger.LogInformation("Found existing PetFlow calendar for user {UserId}: {CalId}", userId, targetCalendarId);
                    }
                    else
                    {
                        // Create new
                        _logger.LogInformation("Creating new PetFlow calendar for user {UserId}", userId);
                        var newCal = new Calendar { Summary = "PetFlow" };
                        var createdCal = await calendarService.Calendars.Insert(newCal).ExecuteAsync();
                        targetCalendarId = createdCal.Id;

                        // Create Welcome Event
                        try 
                        {
                            var welcomeEvent = new Event
                            {
                                Summary = "Bem-vindo ao PetFlow!",
                                Description = "Este calendário agora está conectado ao seu PetFlow.",
                                Start = new EventDateTime { DateTimeDateTimeOffset = DateTime.UtcNow.AddMinutes(10) },
                                End = new EventDateTime { DateTimeDateTimeOffset = DateTime.UtcNow.AddMinutes(40) }
                            };
                            await calendarService.Events.Insert(welcomeEvent, targetCalendarId).ExecuteAsync();
                        }
                        catch { /* Ignore welcome event error */ }
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error setting up PetFlow calendar for user {UserId}", userId);
                    // Fallback to primary if everything fails, to avoid breaking the connection entirely
                    targetCalendarId = "primary"; 
                }

                // 3. Save Integration
                var integration = await _context.UserIntegrations
                    .FirstOrDefaultAsync(i => i.UserId == userId && i.Provider == "Google");

                if (integration == null)
                {
                    integration = new UserIntegration
                    {
                        UserId = userId,
                        Provider = "Google",
                        AccessToken = tokenResponse.AccessToken,
                        RefreshToken = tokenResponse.RefreshToken,
                        TokenExpiry = DateTime.UtcNow.AddSeconds(tokenResponse.ExpiresInSeconds ?? 3600),
                        ExternalCalendarId = targetCalendarId,
                        AccountEmail = userEmail,
                        CreatedAt = DateTime.UtcNow
                    };
                    _context.UserIntegrations.Add(integration);
                }
                else
                {
                    integration.AccessToken = tokenResponse.AccessToken;
                    integration.RefreshToken = tokenResponse.RefreshToken ?? integration.RefreshToken;
                    integration.TokenExpiry = DateTime.UtcNow.AddSeconds(tokenResponse.ExpiresInSeconds ?? 3600);
                    integration.ExternalCalendarId = targetCalendarId; // Update target
                    integration.AccountEmail = userEmail ?? integration.AccountEmail;
                    integration.UpdatedAt = DateTime.UtcNow;
                }

                await _context.SaveChangesAsync(CancellationToken.None);

                _logger.LogInformation("Google Calendar integration saved for user {UserId} with CalendarId {CalId}", userId, targetCalendarId);

                return new IntegrationStatusDto
                {
                    IsGoogleCalendarConnected = true,
                    GoogleCalendarId = integration.ExternalCalendarId,
                    GoogleEmail = integration.AccountEmail
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error exchanging code for token for user {UserId}", userId);
                throw;
            }
        }

        public async Task<IntegrationStatusDto> GetStatusAsync(string userId)
        {
            try
            {
                var integration = await _context.UserIntegrations
                    .FirstOrDefaultAsync(i => i.UserId == userId && i.Provider == "Google");

                return new IntegrationStatusDto
                {
                    IsGoogleCalendarConnected = integration != null && !string.IsNullOrEmpty(integration.AccessToken),
                    GoogleCalendarId = integration?.ExternalCalendarId,
                    GoogleEmail = integration?.AccountEmail
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error getting integration status for user {UserId}", userId);
                throw;
            }
        }

        public async Task DisconnectAsync(string userId)
        {
            try
            {
                var integration = await _context.UserIntegrations
                    .FirstOrDefaultAsync(i => i.UserId == userId && i.Provider == "Google");

                if (integration != null)
                {
                    _context.UserIntegrations.Remove(integration);
                    await _context.SaveChangesAsync(CancellationToken.None);
                    _logger.LogInformation("Google Calendar disconnected for user {UserId}", userId);
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error disconnecting Google Calendar for user {UserId}", userId);
                throw;
            }
        }

        public async Task<string?> CreateEventAsync(string userId, string title, string description, DateTime start, DateTime end)
        {
            try
            {
                var service = await GetCalendarServiceAsync(userId);
                if (service == null) 
                {
                    // Throw to inform UI why it failed
                    throw new InvalidOperationException($"Nenhuma conta Google conectada para o usuário {userId}. Conecte em Configurações.");
                }

                var integration = await _context.UserIntegrations
                    .FirstOrDefaultAsync(i => i.UserId == userId && i.Provider == "Google");

                var tzId = await GetTenantTimeZoneIdAsync(userId);
                var tz = PetFlow.Shared.Utils.TimeZoneHelper.GetTimeZone(tzId);
                var startOffset = new DateTimeOffset(start, tz.GetUtcOffset(start));
                var endOffset = new DateTimeOffset(end, tz.GetUtcOffset(end));

                var newEvent = new Event
                {
                    Summary = title,
                    Description = description,
                    Start = new EventDateTime
                    {
                        DateTimeDateTimeOffset = startOffset,
                        TimeZone = tzId
                    },
                    End = new EventDateTime
                    {
                        DateTimeDateTimeOffset = endOffset,
                        TimeZone = tzId
                    }
                };

                var targetCalendarId = integration?.ExternalCalendarId ?? "primary";
                _logger.LogInformation("Creating event in Calendar ID: {CalId} for user {UserId}", targetCalendarId, userId);

                var request = service.Events.Insert(newEvent, targetCalendarId);
                var createdEvent = await request.ExecuteAsync();

                _logger.LogInformation("Event created in Google Calendar for user {UserId}: {EventId}", userId, createdEvent.Id);
                return createdEvent.Id;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error creating event in Google Calendar for user {UserId}. Message: {Msg}", userId, ex.Message);
                // Throw so AppointmentService catches it and formats it for UI
                throw; 
            }
        }

        public async Task UpdateEventAsync(string userId, string eventId, string title, string description, DateTime start, DateTime end)
        {
            try
            {
                var service = await GetCalendarServiceAsync(userId);
                if (service == null) return;

                var integration = await _context.UserIntegrations
                    .FirstOrDefaultAsync(i => i.UserId == userId && i.Provider == "Google");

                var tzId = await GetTenantTimeZoneIdAsync(userId);
                var tz = PetFlow.Shared.Utils.TimeZoneHelper.GetTimeZone(tzId);
                var startOffset = new DateTimeOffset(start, tz.GetUtcOffset(start));
                var endOffset = new DateTimeOffset(end, tz.GetUtcOffset(end));

                var updatedEvent = new Event
                {
                    Summary = title,
                    Description = description,
                    Start = new EventDateTime
                    {
                        DateTimeDateTimeOffset = startOffset,
                        TimeZone = tzId
                    },
                    End = new EventDateTime
                    {
                        DateTimeDateTimeOffset = endOffset,
                        TimeZone = tzId
                    }
                };

                await service.Events.Update(updatedEvent, integration?.ExternalCalendarId ?? "primary", eventId).ExecuteAsync();
                _logger.LogInformation("Event updated in Google Calendar for user {UserId}: {EventId}", userId, eventId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating event in Google Calendar for user {UserId}", userId);
                throw;
            }
        }

        public async Task DeleteEventAsync(string userId, string eventId)
        {
            try
            {
                var service = await GetCalendarServiceAsync(userId);
                if (service == null) return;

                var integration = await _context.UserIntegrations
                    .FirstOrDefaultAsync(i => i.UserId == userId && i.Provider == "Google");

                await service.Events.Delete(integration?.ExternalCalendarId ?? "primary", eventId).ExecuteAsync();
                _logger.LogInformation("Event deleted from Google Calendar for user {UserId}: {EventId}", userId, eventId);
            }
            catch (Google.GoogleApiException ex) when (ex.Error.Code == 404 || ex.Error.Code == 410)
            {
                _logger.LogWarning("Event {EventId} not found in Google Calendar (404/410). Considering deleted.", eventId);
                // Swallow error to allow local deletion
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error deleting event from Google Calendar for user {UserId}", userId);
                throw;
            }
        }

        public async Task<List<GoogleCalendarEventDto>> GetEventsAsync(string userId, DateTime start, DateTime end)
        {
            try
            {
                var service = await GetCalendarServiceAsync(userId);
                if (service == null) return new List<GoogleCalendarEventDto>();

                var integration = await _context.UserIntegrations
                    .FirstOrDefaultAsync(i => i.UserId == userId && i.Provider == "Google");

                var targetCalendarId = integration?.ExternalCalendarId ?? "primary";
                _logger.LogInformation("Listing events from Calendar ID: {CalId} for user {UserId}", targetCalendarId, userId);

                var request = service.Events.List(targetCalendarId);
                request.TimeMinDateTimeOffset = start;
                request.TimeMaxDateTimeOffset = end;
                request.SingleEvents = true; // Expand recurring events
                request.OrderBy = EventsResource.ListRequest.OrderByEnum.StartTime;

                var events = await request.ExecuteAsync();
                if (events.Items == null) return new List<GoogleCalendarEventDto>();

                var tzId = await GetTenantTimeZoneIdAsync(userId);
                var tz = PetFlow.Shared.Utils.TimeZoneHelper.GetTimeZone(tzId);

                return events.Items.Select(e => new GoogleCalendarEventDto
                {
                    Id = e.Id,
                    Summary = e.Summary,
                    Description = e.Description,
                    Start = e.Start?.DateTimeDateTimeOffset.HasValue == true
                        ? TimeZoneInfo.ConvertTime(e.Start.DateTimeDateTimeOffset.Value, tz).DateTime
                        : (e.Start?.Date != null ? DateTime.Parse(e.Start.Date) : null),
                    End = e.End?.DateTimeDateTimeOffset.HasValue == true
                        ? TimeZoneInfo.ConvertTime(e.End.DateTimeDateTimeOffset.Value, tz).DateTime
                        : (e.End?.Date != null ? DateTime.Parse(e.End.Date) : null)
                }).ToList();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listing events from Google Calendar for user {UserId}", userId);
                return new List<GoogleCalendarEventDto>();
            }
        }

        private async Task<string> GetTenantTimeZoneIdAsync(string userId)
        {
            try
            {
                var user = await _context.Users.FirstOrDefaultAsync(u => u.Id == userId);
                if (user != null && user.TenantId != Guid.Empty)
                {
                    var tenant = await _context.Tenants.FindAsync(user.TenantId);
                    if (!string.IsNullOrWhiteSpace(tenant?.TimeZoneId))
                    {
                        return tenant.TimeZoneId;
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Could not fetch tenant timezone for user {UserId}. Using default.", userId);
            }
            return PetFlow.Shared.Utils.TimeZoneHelper.DefaultTimeZoneId;
        }

        private async Task<CalendarService?> GetCalendarServiceAsync(string userId)
        {
            var integration = await _context.UserIntegrations
                .FirstOrDefaultAsync(i => i.UserId == userId && i.Provider == "Google");

            if (integration == null || string.IsNullOrEmpty(integration.AccessToken))
            {
                _logger.LogWarning("No Google Calendar integration found for user {UserId}", userId);
                return null;
            }

            var flow = GetFlow();
            var issuedUtc = integration.UpdatedAt ?? integration.CreatedAt;
            var expiresInSeconds = (integration.TokenExpiry.HasValue && integration.TokenExpiry > issuedUtc) 
                ? (long?)(integration.TokenExpiry - issuedUtc).Value.TotalSeconds 
                : 3600;

            var tokenResponse = new TokenResponse
            {
                AccessToken = integration.AccessToken,
                RefreshToken = integration.RefreshToken,
                IssuedUtc = issuedUtc,
                ExpiresInSeconds = expiresInSeconds
            };

            var credential = new UserCredential(flow, userId, tokenResponse);

            // Check if token needs refresh
            if (tokenResponse.ExpiresInSeconds < 300 && !string.IsNullOrEmpty(integration.RefreshToken))
            {
                try
                {
                    await credential.RefreshTokenAsync(CancellationToken.None);
                    integration.AccessToken = credential.Token.AccessToken;
                    integration.TokenExpiry = DateTime.UtcNow.AddSeconds(credential.Token.ExpiresInSeconds ?? 3600);
                    await _context.SaveChangesAsync(CancellationToken.None);
                }
                catch (TokenResponseException tokenEx) when (tokenEx.Error?.Error == "invalid_grant")
                {
                    _logger.LogWarning("Token has been revoked for user {UserId}. Disconnecting integration.", userId);
                    
                    // Token has been revoked - disconnect the integration
                    _context.UserIntegrations.Remove(integration);
                    await _context.SaveChangesAsync(CancellationToken.None);
                    
                    // Throw a user-friendly exception
                    throw new InvalidOperationException("Sua conexão com o Google Calendar expirou. Por favor, reconecte sua conta em Configurações.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error refreshing Google token for user {UserId}", userId);
                    throw new InvalidOperationException("Erro ao atualizar token do Google Calendar. Por favor, reconecte sua conta em Configurações.");
                }
            }

            return new CalendarService(new BaseClientService.Initializer
            {
                HttpClientInitializer = credential,
                ApplicationName = "PetFlow"
            });
        }
        public async Task<List<GoogleCalendarListEntryDto>> ListCalendarsAsync(string userId)
        {
            try
            {
                var service = await GetCalendarServiceAsync(userId);
                if (service == null) return new List<GoogleCalendarListEntryDto>();

                var request = service.CalendarList.List();
                request.MinAccessRole = CalendarListResource.ListRequest.MinAccessRoleEnum.Writer; // Must be able to write
                
                var feed = await request.ExecuteAsync();
                
                return feed.Items.Select(c => new GoogleCalendarListEntryDto
                {
                    Id = c.Id,
                    Summary = c.SummaryOverride ?? c.Summary,
                    Primary = c.Primary ?? false,
                    BackgroundColor = c.BackgroundColor
                }).ToList();
            }
            catch (InvalidOperationException ex) when (ex.Message.Contains("Google Calendar"))
            {
                // Token expired or integration issue - log and return empty list
                _logger.LogWarning(ex, "Google Calendar integration issue for user {UserId}: {Message}", userId, ex.Message);
                return new List<GoogleCalendarListEntryDto>();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error listing calendars for user {UserId}", userId);
                return new List<GoogleCalendarListEntryDto>();
            }
        }

        public async Task UpdateCalendarSettingsAsync(string userId, UpdateCalendarSettingsDto dto)
        {
            try
            {
                var service = await GetCalendarServiceAsync(userId);
                if (service == null) throw new InvalidOperationException("Not connected to Google");

                var integration = await _context.UserIntegrations
                    .FirstOrDefaultAsync(i => i.UserId == userId && i.Provider == "Google");
                
                if (integration == null) throw new InvalidOperationException("Integration record not found");

                string targetCalendarId;

                if (dto.CreateNew)
                {
                    // Create new calendar
                    _logger.LogInformation("Creating new secondary calendar: {Name}", dto.NewCalendarName);
                    var newCal = new Calendar { Summary = dto.NewCalendarName ?? "PetFlow" };
                    var created = await service.Calendars.Insert(newCal).ExecuteAsync();
                    targetCalendarId = created.Id;
                    _logger.LogInformation("New calendar created successfully. ID: {CalId}", targetCalendarId);

                    // Create a welcome event to verify connectivity and visibility
                    try 
                    {
                        var welcomeEvent = new Event
                        {
                            Summary = "Bem-vindo ao PetFlow!",
                            Description = "Este calendário agora está conectado ao seu PetFlow.",
                            Start = new EventDateTime { DateTimeDateTimeOffset = DateTime.UtcNow.AddMinutes(10) },
                            End = new EventDateTime { DateTimeDateTimeOffset = DateTime.UtcNow.AddMinutes(40) }
                        };
                        await service.Events.Insert(welcomeEvent, targetCalendarId).ExecuteAsync();
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Failed to create welcome event in new calendar.");
                    }
                }
                else
                {
                    if (string.IsNullOrEmpty(dto.CalendarId)) throw new ArgumentException("CalendarId required");
                    targetCalendarId = dto.CalendarId;
                }

                // IMPORTANT: Ensure we are updating the tracked entity
                integration.ExternalCalendarId = targetCalendarId;
                integration.UpdatedAt = DateTime.UtcNow;
                
                // Force state to Modified just in case - REMOVED due to Interface limitations
                // EF Core Change Tracker handles this automatically if tracked.
                
                await _context.SaveChangesAsync(CancellationToken.None);
                _logger.LogInformation("Updated calendar target for user {UserId} to {CalId} in DB", userId, targetCalendarId);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Error updating calendar settings for user {UserId}", userId);
                throw;
            }
        }
    }
}
