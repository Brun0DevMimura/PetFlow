using Blazored.LocalStorage;
using System.Net.Http.Headers;

namespace PetFlow.Blazor.Auth
{
    public class AuthorizationMessageHandler : DelegatingHandler
    {
        private readonly ILocalStorageService _localStorage;
        private readonly Services.VersionCheckService _versionService;

        public AuthorizationMessageHandler(ILocalStorageService localStorage, Services.VersionCheckService versionService)
        {
            _localStorage = localStorage;
            _versionService = versionService;
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var token = await _localStorage.GetItemAsync<string>("authToken");
            
            bool sentToken = false;
            if (!string.IsNullOrWhiteSpace(token))
            {
                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
                sentToken = true;
            }

            var response = await base.SendAsync(request, cancellationToken);

            if (response.StatusCode == System.Net.HttpStatusCode.Unauthorized && sentToken)
            {
                // Only trigger session expired if we actually sent a token and it was rejected.
                // If we didn't send a token (e.g. public endpoint or probing), we shouldn't warn about session expiration.
                _versionService.TriggerSessionExpired();
            }

            return response;
        }
    }
}
