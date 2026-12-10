using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Settings;
using PetFlow.Domain.Enums;

namespace PetFlow.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class SettingsController : ControllerBase
    {
        private readonly IPetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IWebHostEnvironment _environment;
        private readonly IEmailService _emailService;

        public SettingsController(
            IPetFlowDbContext context,
            ICurrentUserService currentUserService,
            UserManager<ApplicationUser> userManager,
            IWebHostEnvironment environment,
            IEmailService emailService)
        {
            _context = context;
            _currentUserService = currentUserService;
            _userManager = userManager;
            _environment = environment;
            _emailService = emailService;
        }

        [AllowAnonymous]
        [HttpGet("appearance")]
        public async Task<ActionResult<AppearanceSettingsDto>> GetAppearance()
        {
            var tenantId = _currentUserService.TenantId;
            var tenant = tenantId != Guid.Empty ? await _context.Tenants.FindAsync(tenantId) : null;
            
            if (tenant == null) 
            {
                return Ok(new AppearanceSettingsDto
                {
                    PrimaryColor = "#3B82F6",
                    SecondaryColor = "#64748B",
                    AppTitle = "PetFlow",
                    BusinessType = BusinessType.Health
                });
            }

            return Ok(new AppearanceSettingsDto
            {
                PrimaryColor = tenant.PrimaryColor ?? "#3B82F6",
                SecondaryColor = tenant.SecondaryColor ?? "#64748B",
                AppTitle = tenant.AppTitle ?? "PetFlow",
                LogoUrl = tenant.LogoUrl,
                BusinessType = tenant.BusinessType
            });
        }

        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpPost("appearance")]
        public async Task<IActionResult> UpdateAppearance([FromBody] AppearanceSettingsDto dto)
        {
            var tenantId = _currentUserService.TenantId;
            var tenant = await _context.Tenants.FindAsync(tenantId);
            
            if (tenant == null) return NotFound();

            tenant.PrimaryColor = dto.PrimaryColor;
            tenant.SecondaryColor = dto.SecondaryColor;
            tenant.AppTitle = dto.AppTitle;
            tenant.LogoUrl = dto.LogoUrl;
            tenant.BusinessType = dto.BusinessType;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpGet("clinic")]
        public async Task<ActionResult<ClinicSettingsDto>> GetClinic()
        {
            var tenantId = _currentUserService.TenantId;
            var tenant = await _context.Tenants.FindAsync(tenantId);
            
            if (tenant == null) return NotFound();

            return Ok(new ClinicSettingsDto
            {
                Name = tenant.Name,
                Document = tenant.Document,
                Phone = tenant.Phone,
                Email = tenant.Email,
                ZipCode = tenant.ZipCode,
                Street = tenant.Street,
                Number = tenant.Number,
                Complement = tenant.Complement,
                Neighborhood = tenant.Neighborhood,
                City = tenant.City,
                State = tenant.State,
                GoogleMapsUrl = tenant.GoogleMapsUrl,
                GoogleReviewUrl = tenant.GoogleReviewUrl,
                TimeZoneId = tenant.TimeZoneId ?? "America/Sao_Paulo"
            });
        }

        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpPost("clinic")]
        public async Task<IActionResult> UpdateClinic([FromBody] ClinicSettingsDto dto)
        {
            var tenantId = _currentUserService.TenantId;
            var tenant = await _context.Tenants.FindAsync(tenantId);
            
            if (tenant == null) return NotFound();

            tenant.Name = dto.Name;
            tenant.Document = dto.Document;
            tenant.Phone = dto.Phone;
            tenant.Email = dto.Email;
            tenant.ZipCode = dto.ZipCode;
            tenant.Street = dto.Street;
            tenant.Number = dto.Number;
            tenant.Complement = dto.Complement;
            tenant.Neighborhood = dto.Neighborhood;
            tenant.City = dto.City;
            tenant.State = dto.State;
            tenant.GoogleMapsUrl = dto.GoogleMapsUrl;
            tenant.GoogleReviewUrl = dto.GoogleReviewUrl;
            tenant.TimeZoneId = string.IsNullOrWhiteSpace(dto.TimeZoneId) ? "America/Sao_Paulo" : dto.TimeZoneId;

            await _context.SaveChangesAsync();
            return NoContent();
        }

        [HttpGet("profile")]
        public async Task<ActionResult<UserProfileDto>> GetProfile()
        {
            // Se estiver em sessão de suporte (impersonate), exibe o perfil do usuário do estúdio delegado
            if (_currentUserService.IsImpersonating && !string.IsNullOrEmpty(_currentUserService.ImpersonatedUserId))
            {
                var impersonatedUser = await _userManager.FindByIdAsync(_currentUserService.ImpersonatedUserId);
                if (impersonatedUser != null)
                {
                    return Ok(new UserProfileDto
                    {
                        FullName = impersonatedUser.FullName,
                        Nickname = impersonatedUser.Nickname,
                        Email = impersonatedUser.Email
                    });
                }

                // Fallback para as claims caso o registro não seja recuperado diretamente
                return Ok(new UserProfileDto
                {
                    FullName = _currentUserService.ImpersonatedUserName ?? string.Empty,
                    Nickname = _currentUserService.ImpersonatedUserName,
                    Email = _currentUserService.ImpersonatedUserEmail
                });
            }

            var userId = _currentUserService.UserId;
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound();

            return Ok(new UserProfileDto
            {
                FullName = user.FullName,
                Nickname = user.Nickname,
                Email = user.Email
            });
        }

        [HttpPost("profile")]
        public async Task<IActionResult> UpdateProfile([FromBody] UserProfileDto dto)
        {
            var targetUserId = _currentUserService.IsImpersonating && !string.IsNullOrEmpty(_currentUserService.ImpersonatedUserId)
                ? _currentUserService.ImpersonatedUserId
                : _currentUserService.UserId;

            if (string.IsNullOrEmpty(targetUserId)) return Unauthorized();

            var user = await _userManager.FindByIdAsync(targetUserId);
            if (user == null) return NotFound();

            user.Nickname = dto.Nickname;
            user.FullName = dto.FullName;
            
            await _userManager.UpdateAsync(user);
            return NoContent();
        }

        [HttpPost("change-password")]
        public async Task<IActionResult> ChangePassword([FromBody] ChangePasswordDto dto)
        {
            // Bloqueio de segurança: Sessão de suporte não pode alterar senhas de clientes (RFC 8693 / LGPD)
            if (_currentUserService.IsImpersonating)
            {
                return StatusCode(StatusCodes.Status403Forbidden, new 
                { 
                    message = "A alteração de senha está bloqueada durante uma sessão de suporte. Para redefinir o acesso do cliente, oriente-o a utilizar o fluxo de redefinição segura de senha." 
                });
            }

            var userId = _currentUserService.UserId;
            if (string.IsNullOrEmpty(userId)) return Unauthorized();

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null) return NotFound();

            var result = await _userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
            if (!result.Succeeded)
            {
                return BadRequest(result.Errors);
            }

            return NoContent();
        }

        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpPost("upload-logo")]
        public async Task<ActionResult<object>> UploadLogo(IFormFile file)
        {
            if (file == null || file.Length == 0) return BadRequest("Nenhum arquivo enviado.");

            const long maxLogoBytes = 2 * 1024 * 1024; // 2 MB
            if (file.Length > maxLogoBytes)
                return BadRequest("A imagem da logo deve ter no máximo 2 MB.");

            var ext = Path.GetExtension(file.FileName)?.ToLowerInvariant();
            var allowedMimeByExt = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                [".png"] = "image/png",
                [".jpg"] = "image/jpeg",
                [".jpeg"] = "image/jpeg",
                [".webp"] = "image/webp",
                [".gif"] = "image/gif"
            };

            if (string.IsNullOrEmpty(ext) || !allowedMimeByExt.TryGetValue(ext, out var contentType))
                return BadRequest("Formato de imagem inválido. Utilize PNG, JPG, WEBP ou GIF.");

            using var ms = new MemoryStream();
            await file.CopyToAsync(ms);
            var bytes = ms.ToArray();

            if (!HasValidImageSignature(bytes))
                return BadRequest("O arquivo enviado não é uma imagem válida.");

            // UI-18: Persistir logo diretamente no banco como Data URI Base64 para sobreviver a rebuilds/redeploys de container Docker.
            var dataUri = $"data:{contentType};base64,{Convert.ToBase64String(bytes)}";

            var tenantId = _currentUserService.TenantId;
            if (tenantId != Guid.Empty)
            {
                var tenant = await _context.Tenants.FindAsync(tenantId);
                if (tenant == null) return NotFound("Clínica não encontrada.");

                tenant.LogoUrl = dataUri;
                await _context.SaveChangesAsync();
            }

            return Ok(new { url = dataUri });
        }

        private static bool HasValidImageSignature(byte[] bytes)
        {
            if (bytes.Length < 12) return false;
            // PNG: 89 50 4E 47
            if (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return true;
            // JPEG: FF D8 FF
            if (bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF) return true;
            // GIF: 47 49 46 38
            if (bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x38) return true;
            // WEBP: RIFF....WEBP
            if (bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
                bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50) return true;
            return false;
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("test-email")]
        public async Task<IActionResult> TestEmail([FromQuery] string to)
        {
            if (string.IsNullOrWhiteSpace(to)) 
                return BadRequest(new { success = false, message = "Informe o e-mail de destino no parâmetro 'to'." });

            try
            {
                await _emailService.SendEmailAsync(
                    to, 
                    "[PetFlow] Teste de Envio Brevo", 
                    $@"<div style='font-family: Arial, sans-serif; padding: 20px; border: 1px solid #e2e8f0; border-radius: 8px;'>
                        <h2 style='color: #2563eb;'>PetFlow - Teste de E-mail</h2>
                        <p>Seu serviço de envio de e-mails da <strong>Brevo</strong> está funcionando perfeitamente no PetFlow!</p>
                        <hr style='border: 0; border-top: 1px solid #e2e8f0; margin: 15px 0;' />
                        <small style='color: #64748b;'>Disparado via PetFlow API em {DateTime.UtcNow:dd/MM/yyyy HH:mm:ss} UTC.</small>
                    </div>"
                );
                return Ok(new { success = true, message = $"E-mail de teste enviado com sucesso para {to}!" });
            }
            catch (Exception ex)
            {
                return BadRequest(new { success = false, error = ex.Message });
            }
        }
    }
}
