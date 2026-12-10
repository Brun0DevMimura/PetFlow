using System.Collections.Generic;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetFlow.Application.Interfaces;
using PetFlow.Shared.DTOs.Messages;

namespace PetFlow.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class MessagesController : ControllerBase
    {
        private readonly IMessageTemplateService _service;

        public MessagesController(IMessageTemplateService service)
        {
            _service = service;
        }

        [HttpGet("templates")]
        public async Task<ActionResult<List<MessageTemplateDto>>> GetAllTemplates()
        {
            return Ok(await _service.GetAllAsync());
        }

        [HttpPost("templates")]
        public async Task<ActionResult<MessageTemplateDto>> UpdateTemplate(UpdateMessageTemplateDto dto)
        {
            return Ok(await _service.UpdateAsync(dto));
        }
    }
}
