using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Messages;

namespace PetFlow.Infrastructure.Services
{
    public class MessageTemplateService : IMessageTemplateService
    {
        private readonly IPetFlowDbContext _context;

        private readonly IAuditLogService _auditLogService;

        public MessageTemplateService(IPetFlowDbContext context, IAuditLogService auditLogService)
        {
            _context = context;
            _auditLogService = auditLogService;
        }

        public async Task<List<MessageTemplateDto>> GetAllAsync(CancellationToken ct = default)
        {
            var templates = await _context.MessageTemplates
                .OrderBy(t => t.Status)
                .ToListAsync(ct);

            return templates.Select(MapToDto).ToList();
        }

        public async Task<MessageTemplateDto> UpdateAsync(UpdateMessageTemplateDto dto, CancellationToken ct = default)
        {
            var template = await _context.MessageTemplates
                .FirstOrDefaultAsync(t => t.Status == dto.Status, ct);

            if (template == null)
            {
                template = new MessageTemplate
                {
                    Status = dto.Status,
                    Content = dto.Content,
                    Active = dto.Active
                };
                _context.MessageTemplates.Add(template);
            }
            else
            {
                template.Content = dto.Content;
                template.Active = dto.Active;
            }

            var action = template.Id == Guid.Empty ? "Create" : "Update";
            var oldValues = template.Id == Guid.Empty ? null : new { template.Content, template.Active };
            
            await _context.SaveChangesAsync(ct);
            await _auditLogService.LogActionAsync(action, "MessageTemplate", template.Id.ToString(), $"Template de mensagem {template.Status} atualizado.", oldValues, template);
            return MapToDto(template);
        }

        private static MessageTemplateDto MapToDto(MessageTemplate t) => new()
        {
            Id = t.Id,
            Status = t.Status,
            Content = t.Content,
            Active = t.Active
        };
    }
}
