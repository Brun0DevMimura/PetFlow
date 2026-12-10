using PetFlow.Shared.DTOs.Integrations;

namespace PetFlow.Application.Interfaces
{
    public interface IGoogleCalendarService
    {
        string GetAuthUrl(string redirectUri);
        Task<IntegrationStatusDto> ExchangeCodeForTokenAsync(string userId, string code, string redirectUri);
        Task<IntegrationStatusDto> GetStatusAsync(string userId);
        Task DisconnectAsync(string userId);
        Task<string?> CreateEventAsync(string userId, string title, string description, DateTime start, DateTime end);
        Task<List<GoogleCalendarEventDto>> GetEventsAsync(string userId, DateTime start, DateTime end);
        Task UpdateEventAsync(string userId, string eventId, string title, string description, DateTime start, DateTime end);
        Task DeleteEventAsync(string userId, string eventId);
        
        Task<List<GoogleCalendarListEntryDto>> ListCalendarsAsync(string userId);
        Task UpdateCalendarSettingsAsync(string userId, UpdateCalendarSettingsDto dto);
    }
}
