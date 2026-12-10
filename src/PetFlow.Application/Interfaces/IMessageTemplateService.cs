using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using PetFlow.Shared.DTOs.Messages;

namespace PetFlow.Application.Interfaces
{
    public interface IMessageTemplateService
    {
        Task<List<MessageTemplateDto>> GetAllAsync(CancellationToken ct = default);
        Task<MessageTemplateDto> UpdateAsync(UpdateMessageTemplateDto dto, CancellationToken ct = default);
    }
}
