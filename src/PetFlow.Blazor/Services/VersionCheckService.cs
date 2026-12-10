using System.Net.Http.Json;

namespace PetFlow.Blazor.Services
{
    public class VersionCheckService
    {
        private readonly HttpClient _http;
        private string? _currentVersion;
        public event Action? OnVersionChanged;
        public event Action? OnSessionExpired;

        public VersionCheckService(HttpClient http)
        {
            _http = http;
        }

        public async Task StartChecking()
        {
            try
            {
                var response = await _http.GetFromJsonAsync<VersionInfo>("version.json?t=" + DateTime.Now.Ticks);
                if (response != null)
                {
                    _currentVersion = response.Version;
                }

                // Check every 5 minutes
                _ = Task.Run(async () =>
                {
                    while (true)
                    {
                        await Task.Delay(TimeSpan.FromMinutes(5));
                        await CheckVersion();
                    }
                });
            }
            catch { /* Ignore errors on startup */ }
        }

        public async Task CheckVersion()
        {
            try
            {
                // Add timestamp to avoid caching
                var response = await _http.GetFromJsonAsync<VersionInfo>("version.json?t=" + DateTime.Now.Ticks);
                if (response != null && _currentVersion != null && response.Version != _currentVersion)
                {
                    OnVersionChanged?.Invoke();
                }
            }
            catch
            {
                // Silently fail if network error
            }
        }

        public void TriggerSessionExpired()
        {
            OnSessionExpired?.Invoke();
        }

        private class VersionInfo
        {
            public string Version { get; set; } = "";
            public string Date { get; set; } = "";
        }
    }
}
