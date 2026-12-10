using System;

namespace PetFlow.Shared.Utils
{
    public static class CalendarLinkGenerator
    {
        public static string GenerateGoogleCalendarLink(string title, DateTime start, DateTime end, string? details = null, string? location = null)
        {
            // Format: YYYYMMDDTHHMMSSZ (Google Calendar requires UTC for TEMPLATE links usually, or local if no Z)
            // But for universal compatibility, Z (UTC) is safest.
            string format = "yyyyMMddTHHmmssZ";
            string startStr = start.ToUniversalTime().ToString(format);
            string endStr = end.ToUniversalTime().ToString(format);

            string url = $"https://www.google.com/calendar/render?action=TEMPLATE" +
                         $"&text={Uri.EscapeDataString(title)}" +
                         $"&dates={startStr}/{endStr}";
            
            if (!string.IsNullOrEmpty(details))
                url += $"&details={Uri.EscapeDataString(details)}";
                
            if (!string.IsNullOrEmpty(location))
                url += $"&location={Uri.EscapeDataString(location)}";

            return url;
        }
    }
}
