using System.Collections.Generic;
using System.Net.Http;
using System.Net.Http.Json;
using System.Threading;
using System.Threading.Tasks;
using PetFlow.Shared.DTOs.Messages;

namespace PetFlow.Blazor.Services
{
    public class MessageTemplateService : IMessageTemplateService
    {
        private readonly HttpClient _http;
        private const string BaseUrl = "api/messages/templates";

        public MessageTemplateService(HttpClient http)
        {
            _http = http;
        }

        public async Task<List<MessageTemplateDto>> GetAllAsync(CancellationToken ct = default)
        {
            return await _http.GetFromJsonAsync<List<MessageTemplateDto>>(BaseUrl, ct) ?? new List<MessageTemplateDto>();
        }

        public async Task<MessageTemplateDto> UpdateAsync(UpdateMessageTemplateDto dto, CancellationToken ct = default)
        {
            var response = await _http.PostAsJsonAsync(BaseUrl, dto, ct);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadFromJsonAsync<MessageTemplateDto>(cancellationToken: ct) ?? throw new System.Exception("Failed");
        }
    }
}
