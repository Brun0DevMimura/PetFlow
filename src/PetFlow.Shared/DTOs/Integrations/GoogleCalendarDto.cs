using System;

namespace PetFlow.Shared.DTOs.Integrations
{
    public class ConnectGoogleCalendarDto
    {
        public string Code { get; set; } = string.Empty;
        public string RedirectUri { get; set; } = string.Empty;
    }

    public class IntegrationStatusDto
    {
        public bool IsGoogleCalendarConnected { get; set; }
        public string? GoogleCalendarId { get; set; }
        public string? GoogleEmail { get; set; }
    }

    public class GoogleCalendarListEntryDto
    {
        public string Id { get; set; } = string.Empty;
        public string Summary { get; set; } = string.Empty;
        public bool Primary { get; set; }
        public string BackgroundColor { get; set; } = string.Empty;
    }

    public class UpdateCalendarSettingsDto
    {
        public string CalendarId { get; set; } = string.Empty;
        public bool CreateNew { get; set; }
        public string NewCalendarName { get; set; } = "PetFlow";
    }
}
