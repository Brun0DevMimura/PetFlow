using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using PetFlow.Application.Interfaces;
using PetFlow.Shared.DTOs.Copilot;

namespace PetFlow.Api.Controllers
{
    [ApiController]
    [Route("api/copilot")]
    [Route("api/secretaria")]
    [Authorize]
    public class CopilotController : ControllerBase
    {
        private readonly ICopilotService _copilotService;
        private readonly ICurrentUserService _currentUserService;
        private readonly ILogger<CopilotController> _logger;

        private const long MaxUploadBytes = 5 * 1024 * 1024; // 5 MB (Spec Guardrail #6)

        private static readonly HashSet<string> AllowedAudioTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "audio/webm", "audio/mp4", "audio/ogg", "audio/wav", "audio/mpeg", "audio/x-m4a"
        };

        private static readonly HashSet<string> AllowedImageTypes = new(StringComparer.OrdinalIgnoreCase)
        {
            "image/jpeg", "image/jpg", "image/png", "image/webp"
        };

        public CopilotController(
            ICopilotService copilotService,
            ICurrentUserService currentUserService,
            ILogger<CopilotController> logger)
        {
            _copilotService = copilotService;
            _currentUserService = currentUserService;
            _logger = logger;
        }

        [HttpPost("chat")]
        public async Task<ActionResult<CopilotChatResponseDto>> Chat([FromBody] CopilotChatRequestDto request, CancellationToken ct)
        {
            if (string.IsNullOrWhiteSpace(request.Message))
                return BadRequest(new { Message = "Digite uma mensagem para a SecretarIA." });

            try
            {
                var result = await _copilotService.ChatAsync(request, ct);
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[SecretarIA] Erro no endpoint Chat. TenantId={TenantId}, UserId={UserId}",
                    _currentUserService.TenantId, _currentUserService.UserId);
                throw;
            }
        }

        [HttpPost("voice-evolution")]
        [RequestSizeLimit(MaxUploadBytes + 1024 * 256)]
        public async Task<ActionResult<CopilotChatResponseDto>> VoiceEvolution(
            [FromForm] IFormFile audio,
            [FromForm] Guid? activePatientId,
            [FromForm] string? extraContext,
            CancellationToken ct)
        {
            if (audio == null || audio.Length == 0)
                return BadRequest(new { Message = "Envie um arquivo de áudio válido." });

            if (audio.Length > MaxUploadBytes)
                return BadRequest(new { Message = "O áudio excede o limite máximo de 5 MB (120 segundos)." });

            var baseContentType = (audio.ContentType ?? "audio/webm").Split(';')[0].Trim();
            if (!AllowedAudioTypes.Contains(baseContentType))
                return BadRequest(new { Message = $"Formato de áudio não suportado: {baseContentType}." });

            using var ms = new MemoryStream();
            await audio.CopyToAsync(ms, ct);

            try
            {
                var result = await _copilotService.ProcessVoiceEvolutionAsync(ms.ToArray(), baseContentType, activePatientId, extraContext, ct);
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[SecretarIA] Erro no endpoint VoiceEvolution. TenantId={TenantId}, UserId={UserId}, PatientId={PatientId}",
                    _currentUserService.TenantId, _currentUserService.UserId, activePatientId);
                throw;
            }
        }

        [HttpPost("vision")]
        [RequestSizeLimit(MaxUploadBytes + 1024 * 256)]
        public async Task<ActionResult<CopilotChatResponseDto>> Vision(
            [FromForm] IFormFile image,
            [FromForm] string? mode,
            [FromForm] Guid? activePatientId,
            [FromForm] string? prompt,
            CancellationToken ct)
        {
            if (image == null || image.Length == 0)
                return BadRequest(new { Message = "Envie uma imagem válida." });

            if (image.Length > MaxUploadBytes)
                return BadRequest(new { Message = "A imagem excede o limite máximo de 5 MB." });

            var ext = Path.GetExtension(image.FileName ?? string.Empty).ToLowerInvariant();
            if (!string.IsNullOrEmpty(ext) && ext is not (".jpg" or ".jpeg" or ".png" or ".webp"))
                return BadRequest(new { Message = "Apenas imagens JPG, PNG ou WEBP são permitidas. Arquivos .zip, .txt, vídeos ou executáveis são bloqueados." });

            var baseContentType = (image.ContentType ?? "image/jpeg").Split(';')[0].Trim();
            if (!AllowedImageTypes.Contains(baseContentType))
                return BadRequest(new { Message = $"Formato de arquivo não permitido: {baseContentType}. Envie apenas imagens JPG, PNG ou WEBP." });

            using var ms = new MemoryStream();
            await image.CopyToAsync(ms, ct);
            var bytes = ms.ToArray();

            if (!IsValidImageMagicBytes(bytes))
                return BadRequest(new { Message = "Assinatura binária inválida. O arquivo não é uma imagem JPG, PNG ou WEBP legítima." });

            try
            {
                // Processamento estritamente em memória (Zero Persistência em disco ou banco)
                var result = await _copilotService.ProcessVisionAsync(bytes, baseContentType, mode ?? "exam", activePatientId, prompt, ct);
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[SecretarIA] Erro no endpoint Vision. TenantId={TenantId}, UserId={UserId}, Mode={Mode}",
                    _currentUserService.TenantId, _currentUserService.UserId, mode ?? "exam");
                throw;
            }
        }

        private static bool IsValidImageMagicBytes(byte[] bytes)
        {
            if (bytes.Length < 12) return false;

            // JPEG: FF D8 FF
            if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
                return true;

            // PNG: 89 50 4E 47 0D 0A 1A 0A
            if (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
                bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
                return true;

            // WEBP: RIFF....WEBP
            if (bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
                bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50)
                return true;

            return false;
        }

        [HttpGet("patient-briefing/{patientId:guid}")]
        public async Task<ActionResult<PatientBriefingDto>> GetPatientBriefing(Guid patientId, CancellationToken ct)
        {
            try
            {
                var result = await _copilotService.GetPatientBriefingAsync(patientId, ct);
                return Ok(result);
            }
            catch (KeyNotFoundException)
            {
                return NotFound(new { Message = "Paciente não encontrado." });
            }
        }

        [HttpPost("execute-action")]
        public async Task<ActionResult<ExecuteCopilotActionResponseDto>> ExecuteAction([FromBody] ExecuteCopilotActionRequestDto request, CancellationToken ct)
        {
            try
            {
                var result = await _copilotService.ExecuteActionAsync(request, ct);
                if (!result.Success)
                {
                    _logger.LogWarning("[SecretarIA] ExecuteAction retornou falha controlada. TenantId={TenantId}, UserId={UserId}, ActionType={ActionType}, Message={Message}",
                        _currentUserService.TenantId, _currentUserService.UserId, request.ActionType, result.Message);
                }
                return Ok(result);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[SecretarIA] Erro inesperado no endpoint ExecuteAction. TenantId={TenantId}, UserId={UserId}, ActionType={ActionType}",
                    _currentUserService.TenantId, _currentUserService.UserId, request.ActionType);
                throw;
            }
        }

        // =========================================================================
        // AI-04: GOVERNANÇA & TELA DE CONTROLE DE LIMITES DE IA (ADMIN / SUPERADMIN)
        // =========================================================================

        [HttpGet("governance")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<ActionResult<AiGovernanceOverviewDto>> GetGovernance(CancellationToken ct)
        {
            var isSuperAdmin = User.IsInRole("SuperAdmin");
            var result = await _copilotService.GetGovernanceOverviewAsync(includeAllTenants: isSuperAdmin, ct);
            return Ok(result);
        }

        [HttpPut("governance/limits")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<ActionResult<AiQuotaStatusDto>> UpdateOwnTenantLimits([FromBody] UpdateTenantAiLimitDto dto, CancellationToken ct)
        {
            var updated = await _copilotService.UpdateTenantAiLimitAsync(_currentUserService.TenantId, dto, ct);
            if (updated == null) return NotFound();
            return Ok(updated);
        }

        [HttpPut("governance/tenants/{tenantId:guid}/limits")]
        [Authorize(Roles = "SuperAdmin")]
        public async Task<ActionResult<AiQuotaStatusDto>> UpdateAnyTenantLimits(Guid tenantId, [FromBody] UpdateTenantAiLimitDto dto, CancellationToken ct)
        {
            var updated = await _copilotService.UpdateTenantAiLimitAsync(tenantId, dto, ct);
            if (updated == null) return NotFound();
            return Ok(updated);
        }
    }
}
