using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.IdentityModel.Tokens;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Shared.DTOs.Auth;
using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace PetFlow.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    public class AuthController : ControllerBase
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IConfiguration _configuration;
        private readonly IEmailService _emailService;
        private readonly ICurrentUserService _currentUserService;
        private readonly PetFlow.Infrastructure.Data.PetFlowDbContext _context;
        private readonly IAuditLogService _auditLogService;
        private readonly ILogger<AuthController> _logger;

        public AuthController(
            UserManager<ApplicationUser> userManager, 
            RoleManager<IdentityRole> roleManager,
            IConfiguration configuration, 
            IEmailService emailService,
            ICurrentUserService currentUserService,
            PetFlow.Infrastructure.Data.PetFlowDbContext context,
            IAuditLogService auditLogService,
            ILogger<AuthController> logger)
        {
            _userManager = userManager;
            _roleManager = roleManager;
            _configuration = configuration;
            _emailService = emailService;
            _currentUserService = currentUserService;
            _context = context;
            _auditLogService = auditLogService;
            _logger = logger;
        }

        [EnableRateLimiting("auth")]
        [HttpPost("register")]
        public async Task<IActionResult> Register([FromBody] RegisterRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            ApplicationUser user;
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Criar a Tenant (Clínica) para o novo usuário
                var newTenant = new Tenant
                {
                    Name = $"Studio de {request.FullName}",
                    Active = true,
                    CreatedAt = DateTime.UtcNow,
                    SubscriptionPlan = "Trial",
                    SubscriptionStatus = "Active",
                    SubscriptionDueDate = DateTime.UtcNow.AddDays(30),
                    TrialStartDate = DateTime.UtcNow,
                    TrialEndDate = DateTime.UtcNow.AddDays(30),
                    MaxUsers = 3
                };

                _context.Tenants.Add(newTenant);
                await _context.SaveChangesAsync();

                // 1.1 Criar Planos padrão para a nova Tenant
                var defaultPlans = new List<Plan>
                {
                    new Plan { TenantId = newTenant.Id, Name = "Plano Mensal", Price = 200.00m, Description = "4 sessões por mês", Active = true },
                    new Plan { TenantId = newTenant.Id, Name = "Plano Trimestral", Price = 540.00m, Description = "12 sessões (3 meses)", Active = true },
                    new Plan { TenantId = newTenant.Id, Name = "Plano Semestral", Price = 1000.00m, Description = "24 sessões (6 meses)", Active = true }
                };
                _context.Plans.AddRange(defaultPlans);
                await _context.SaveChangesAsync();

                // Trim inputs
                request.Email = request.Email.Trim();
                request.FullName = request.FullName.Trim();

                // 2. Criar o Usuário vinculado a essa Tenant
                user = new ApplicationUser
                {
                    UserName = request.Email,
                    Email = request.Email,
                    FullName = request.FullName,
                    TenantId = newTenant.Id
                };

                var result = await _userManager.CreateAsync(user, request.Password);

                if (!result.Succeeded)
                {
                    return BadRequest(result.Errors);
                }

                // Assign Admin role to the new tenant owner
                await _userManager.AddToRoleAsync(user, "Admin");

                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "[Auth] Erro no registro de usuário.");
                return StatusCode(500, "Erro interno ao processar registro. Tente novamente em instantes.");
            }

            try
            {
                var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                var frontendUrl = _configuration["FrontendUrl"] ?? "http://localhost:5208";
                var link = $"{frontendUrl}/confirm-email?userId={user.Id}&token={Uri.EscapeDataString(token)}";

                await _emailService.SendEmailAsync(user.Email!, "Confirme seu Email - PetFlow",
                    $@"
                    <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <h2 style='color: #2563eb;'>Bem-vindo ao PetFlow!</h2>
                        <p>Olá <strong>{user.FullName}</strong>,</p>
                        <p>Obrigado por se registrar. Para ativar sua conta, por favor confirme seu endereço de email clicando no botão abaixo:</p>
                        <div style='text-align: center; margin: 30px 0;'>
                            <a href='{link}' style='background-color: #2563eb; color: white; padding: 12px 24px; text-decoration: none; border-radius: 6px; font-weight: bold;'>Confirmar Email</a>
                        </div>
                        <p style='color: #666; font-size: 14px;'>Se o botão não funcionar, copie e cole o seguinte link no seu navegador:</p>
                        <p style='color: #666; font-size: 12px; word-break: break-all;'>{link}</p>
                    </div>");
            }
            catch (Exception)
            {
                // Ignore email error after transaction commit
            }

            return Ok(new { Message = "Usuário registrado com sucesso. Verifique seu email para confirmar." });
        }

        [HttpPost("confirm-email")]
        public async Task<IActionResult> ConfirmEmail([FromBody] ConfirmEmailRequest request)
        {
            if (string.IsNullOrEmpty(request.UserId) || string.IsNullOrEmpty(request.Token))
                return BadRequest("Invalid request");

            var user = await _userManager.FindByIdAsync(request.UserId);
            if (user == null)
                return BadRequest("Usuário não encontrado.");

            var result = await _userManager.ConfirmEmailAsync(user, request.Token);
            
            if (result.Succeeded)
                return Ok(new { Message = "Email confirmado com sucesso!" });

            return BadRequest(result.Errors);
        }

        [HttpPost("resend-confirmation-email")]
        public async Task<IActionResult> ResendConfirmationEmail([FromBody] ResendConfirmationEmailRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                return BadRequest("O e-mail informado não foi encontrado.");
            }

            if (await _userManager.IsEmailConfirmedAsync(user))
            {
                return BadRequest("Email já confirmado.");
            }

            try
            {
                var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                var frontendUrl = _configuration["FrontendUrl"] ?? "http://localhost:5208";
                var link = $"{frontendUrl}/confirm-email?userId={user.Id}&token={Uri.EscapeDataString(token)}";

                await _emailService.SendEmailAsync(user.Email!, "Confirme seu Email - PetFlow",
                    $@"
                    <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <h2 style='color: #2563eb;'>Bem-vindo ao PetFlow!</h2>
                        <p>Olá <strong>{user.FullName}</strong>,</p>
                        <p>Foi solicitado o reenvio do link de confirmação. Para ativar sua conta, por favor confirme seu endereço de email clicando no botão abaixo:</p>
                        <div style='text-align: center; margin: 30px 0;'>
                            <a href='{link}' style='background-color: #2563eb; color: white; padding: 12px 24px; text-decoration: none; border-radius: 6px; font-weight: bold;'>Confirmar Email</a>
                        </div>
                        <p style='color: #666; font-size: 14px;'>Se o botão não funcionar, copie e cole o seguinte link no seu navegador:</p>
                        <p style='color: #666; font-size: 12px; word-break: break-all;'>{link}</p>
                    </div>");
            }
            catch (Exception)
            {
                return StatusCode(500, "Erro ao enviar email.");
            }

            return Ok(new { Message = "Se o email estiver cadastrado, um novo link de confirmação foi enviado." });
        }

        [EnableRateLimiting("auth")]
        [HttpPost("login")]
        public async Task<ActionResult<LoginResponse>> Login([FromBody] LoginRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            request.Email = request.Email.Trim();

            var user = await _userManager.FindByEmailAsync(request.Email)
                       ?? await _userManager.FindByNameAsync(request.Email)
                       ?? await _userManager.Users.FirstOrDefaultAsync(u => u.Email == request.Email || u.UserName == request.Email);

            if (user == null)
            {
                return Unauthorized("Credenciais inválidas");
            }

            // SEC-02: Verificar bloqueio por excesso de tentativas (Lockout)
            if (await _userManager.IsLockedOutAsync(user))
            {
                await _auditLogService.LogSecurityActionAsync("LoginLockedOut", user.Id, $"Tentativa de login bloqueada (lockout) para {user.Email}.");
                return StatusCode(StatusCodes.Status429TooManyRequests, "Conta temporariamente bloqueada por excesso de tentativas. Aguarde alguns minutos e tente novamente.");
            }

            var checkPassword = await _userManager.CheckPasswordAsync(user, request.Password);
            if (!checkPassword)
            {
                await _userManager.AccessFailedAsync(user);
                if (await _userManager.IsLockedOutAsync(user))
                {
                    await _auditLogService.LogSecurityActionAsync("LoginLockoutTriggered", user.Id, $"Conta {user.Email} bloqueada após múltiplas falhas de senha.");
                    return StatusCode(StatusCodes.Status429TooManyRequests, "Muitas tentativas incorretas. Sua conta foi temporariamente bloqueada por 15 minutos.");
                }
                return Unauthorized("Credenciais inválidas");
            }

            if (await _userManager.GetAccessFailedCountAsync(user) > 0)
            {
                await _userManager.ResetAccessFailedCountAsync(user);
            }

            if (!await _userManager.IsEmailConfirmedAsync(user))
                 return Unauthorized("Email não confirmado. Por favor, verifique sua caixa de entrada.");

            if (user.TenantId.HasValue && user.TenantId.Value != Guid.Empty)
            {
                var tenant = await _context.Tenants.FindAsync(user.TenantId.Value);
                if (tenant != null && !tenant.Active)
                {
                    var isSuperAdmin = await _userManager.IsInRoleAsync(user, "SuperAdmin") || await _userManager.IsInRoleAsync(user, "SupportAdmin");
                    if (!isSuperAdmin)
                    {
                        return Unauthorized("Sua conta ou estabelecimento está inativo. Entre em contato com o suporte para reativar seu acesso.");
                    }
                }
            }

            // Auto-fix for existing users: If user has no roles, assign Admin
            var roles = (await _userManager.GetRolesAsync(user)).ToList();
            if (!roles.Any())
            {
                if (!await _roleManager.RoleExistsAsync("Admin"))
                {
                    await _roleManager.CreateAsync(new IdentityRole("Admin"));
                }
                await _userManager.AddToRoleAsync(user, "Admin");
                roles.Add("Admin");
            }

            var token = await GenerateJwtToken(user, null);
            
            await _auditLogService.LogSecurityActionAsync("Login", user.Id, $"Usuário {user.Email} logou no sistema.");

            return Ok(new LoginResponse
            {
                Token = token,
                Email = user.Email!,
                FullName = user.FullName,
                Roles = roles
            });
        }

        [EnableRateLimiting("auth")]
        [HttpPost("forgot-password")]
        public async Task<IActionResult> ForgotPassword([FromBody] ForgotPasswordRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
            {
                // Anti-enumeração (OWASP): nunca revelar se o e-mail existe ou não
                return Ok(new { Message = "Se o e-mail estiver cadastrado, enviaremos as instruções de recuperação." });
            }

            if (user.TenantId.HasValue && user.TenantId.Value != Guid.Empty)
            {
                var tenant = await _context.Tenants.FindAsync(user.TenantId.Value);
                if (tenant != null && !tenant.Active)
                {
                    var isSuperAdmin = await _userManager.IsInRoleAsync(user, "SuperAdmin") || await _userManager.IsInRoleAsync(user, "SupportAdmin");
                    if (!isSuperAdmin)
                    {
                        return BadRequest("Sua conta ou estabelecimento está inativo. Entre em contato com o suporte para reativar seu acesso.");
                    }
                }
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var frontendUrl = _configuration["FrontendUrl"] ?? "http://localhost:5208";
            var link = $"{frontendUrl}/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";

            try
            {
                await _emailService.SendEmailAsync(user.Email!, "Recuperação de Senha - PetFlow",
                    $@"
                    <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <h2 style='color: #2563eb;'>Recuperação de Senha</h2>
                        <p>Olá <strong>{user.FullName}</strong>,</p>
                        <p>Recebemos uma solicitação para redefinir sua senha. Clique no botão abaixo para criar uma nova senha:</p>
                        <div style='text-align: center; margin: 30px 0;'>
                            <a href='{link}' style='background-color: #2563eb; color: white; padding: 12px 24px; text-decoration: none; border-radius: 6px; font-weight: bold;'>Redefinir Senha</a>
                        </div>
                        <p style='color: #666; font-size: 14px;'>Se você não solicitou esta alteração, ignore este email.</p>
                        <p style='color: #666; font-size: 12px; word-break: break-all;'>Ou copie e cole este link: {link}</p>
                    </div>");
            }
            catch (Exception)
            {
                return StatusCode(500, "Erro ao enviar email.");
            }

            return Ok(new { Message = "Se o email estiver cadastrado, um link de recuperação foi enviado." });
        }

        [Authorize(Roles = "Admin,Professional,Secretary")]
        [HttpGet("team")]
        public async Task<IActionResult> GetTeam()
        {
            var tenantId = _currentUserService.TenantId;
            var users = await _userManager.Users
                .Where(u => u.TenantId == tenantId)
                .ToListAsync();

            var teamMembers = new List<TeamMemberDto>();
            foreach (var user in users)
            {
                var roles = (await _userManager.GetRolesAsync(user)).ToList();
                teamMembers.Add(new TeamMemberDto
                {
                    Id = user.Id,
                    FullName = user.FullName,
                    Email = user.Email ?? string.Empty,
                    PhoneNumber = user.PhoneNumber,
                    EmailConfirmed = user.EmailConfirmed,
                    RestrictToOwnPatients = user.RestrictToOwnPatients,
                    Roles = roles,
                    AllowedModules = PetFlow.Shared.Constants.StudioModules.ParseAllowedModules(user.AllowedModules, roles)
                });
            }

            return Ok(teamMembers);
        }

        /// <summary>
        /// TEAM-01: Reenvia e-mail de convite/confirmação ou boas-vindas para um membro da equipe.
        /// </summary>
        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpPost("team/{id}/resend-email")]
        public async Task<IActionResult> ResendTeamMemberEmail(string id)
        {
            var tenantId = _currentUserService.TenantId;
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenantId);
            if (user == null) return NotFound("Membro da equipe não encontrado.");
            if (string.IsNullOrWhiteSpace(user.Email)) return BadRequest("O membro não possui e-mail cadastrado.");

            var tenant = await _context.Tenants.FindAsync(tenantId);
            var clinicName = tenant?.Name ?? "PetFlow";
            var frontendUrl = _configuration["FrontendUrl"] ?? "http://localhost:5208";

            if (!user.EmailConfirmed)
            {
                var token = await _userManager.GenerateEmailConfirmationTokenAsync(user);
                var link = $"{frontendUrl}/confirm-email?userId={user.Id}&token={Uri.EscapeDataString(token)}";

                await _emailService.SendEmailAsync(user.Email, $"Convite para {clinicName} - Confirme seu acesso",
                    $@"<div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <h2 style='color: #2563eb;'>Bem-vindo(a) à equipe {clinicName}!</h2>
                        <p>Olá <strong>{user.FullName}</strong>,</p>
                        <p>O administrador da clínica reenviou seu convite de acesso ao PetFlow. Clique no botão abaixo para confirmar seu e-mail:</p>
                        <div style='text-align: center; margin: 28px 0;'>
                            <a href='{link}' style='background-color: #2563eb; color: white; padding: 12px 24px; text-decoration: none; border-radius: 8px; font-weight: bold;'>Confirmar meu Acesso</a>
                        </div>
                        <p style='color: #64748b; font-size: 12px; word-break: break-all;'>Ou copie e cole este link: {link}</p>
                    </div>");
            }
            else
            {
                var loginLink = $"{frontendUrl}/login";
                await _emailService.SendEmailAsync(user.Email, $"Acesso à equipe {clinicName} - PetFlow",
                    $@"<div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <h2 style='color: #2563eb;'>Seu acesso ao {clinicName}</h2>
                        <p>Olá <strong>{user.FullName}</strong>,</p>
                        <p>O administrador da clínica reenviou os dados de acesso ao PetFlow. Seu e-mail já está confirmado e pronto para uso.</p>
                        <div style='text-align: center; margin: 28px 0;'>
                            <a href='{loginLink}' style='background-color: #2563eb; color: white; padding: 12px 24px; text-decoration: none; border-radius: 8px; font-weight: bold;'>Acessar Plataforma</a>
                        </div>
                    </div>");
            }

            await _auditLogService.LogSecurityActionAsync("TeamResendEmail", user.Id,
                $"Admin reenviou e-mail de acesso/confirmação para {user.Email}.");

            return Ok(new { Message = $"E-mail reenviado com sucesso para {user.Email}!" });
        }

        /// <summary>
        /// TEAM-02: Admin gera e envia link seguro de redefinição de senha para um membro da equipe.
        /// </summary>
        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpPost("team/{id}/send-reset-password")]
        public async Task<ActionResult<SupportResetLinkDto>> SendTeamMemberPasswordReset(string id)
        {
            var tenantId = _currentUserService.TenantId;
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenantId);
            if (user == null) return NotFound("Membro da equipe não encontrado.");
            if (string.IsNullOrWhiteSpace(user.Email)) return BadRequest("O membro não possui e-mail cadastrado.");

            var tenant = await _context.Tenants.FindAsync(tenantId);
            var clinicName = tenant?.Name ?? "PetFlow";
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var frontendUrl = _configuration["FrontendUrl"] ?? "http://localhost:5208";
            var link = $"{frontendUrl}/reset-password?email={Uri.EscapeDataString(user.Email)}&token={Uri.EscapeDataString(token)}";

            try
            {
                await _emailService.SendEmailAsync(user.Email, $"Redefinição de Senha - {clinicName}",
                    $@"<div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <h2 style='color: #2563eb;'>Redefinição de Senha</h2>
                        <p>Olá <strong>{user.FullName}</strong>,</p>
                        <p>O administrador de <strong>{clinicName}</strong> enviou um link para você cadastrar ou alterar sua senha de acesso:</p>
                        <div style='text-align: center; margin: 28px 0;'>
                            <a href='{link}' style='background-color: #2563eb; color: white; padding: 12px 24px; text-decoration: none; border-radius: 8px; font-weight: bold;'>Definir Nova Senha</a>
                        </div>
                        <p style='color: #64748b; font-size: 12px; word-break: break-all;'>Ou copie e cole este link: {link}</p>
                    </div>");
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "[Auth] Falha no disparo de e-mail de redefinição de equipe, retornando link para cópia.");
            }

            await _auditLogService.LogSecurityActionAsync("TeamSendResetPassword", user.Id,
                $"Admin gerou e enviou link de redefinição de senha para {user.Email}.");

            return Ok(new SupportResetLinkDto
            {
                UserId = user.Id,
                Email = user.Email,
                FullName = user.FullName,
                PhoneNumber = user.PhoneNumber,
                ResetLink = link,
                SuggestedWhatsAppMessage = $"Olá {user.FullName}! Segue o link seguro para você definir/alterar sua senha de acesso no {clinicName}: {link}"
            });
        }

        /// <summary>
        /// TEAM-03: Admin controla cargo e telas/módulos permitidos para Secretária e Profissional.
        /// </summary>
        [Authorize(Roles = "Admin,SuperAdmin")]
        [HttpPut("team/{id}/permissions")]
        public async Task<IActionResult> UpdateTeamMemberPermissions(string id, [FromBody] UpdateTeamMemberPermissionsRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var tenantId = _currentUserService.TenantId;
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.Id == id && u.TenantId == tenantId);
            if (user == null) return NotFound("Membro da equipe não encontrado.");

            var currentUserId = _userManager.GetUserId(User);
            if (user.Id == currentUserId)
                return BadRequest("Você não pode restringir suas próprias permissões de administrador.");

            if (await _userManager.IsInRoleAsync(user, "Admin") || await _userManager.IsInRoleAsync(user, "SuperAdmin"))
                return BadRequest("Não é possível restringir permissões de um usuário Administrador.");

            if (request.Role != "Professional" && request.Role != "Secretary")
                return BadRequest("Cargo inválido. Utilize 'Professional' ou 'Secretary'.");

            var sanitizedModules = (request.AllowedModules ?? new List<string>())
                .Where(m => PetFlow.Shared.Constants.StudioModules.ValidKeys.Contains(m))
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            var currentRoles = await _userManager.GetRolesAsync(user);
            var removableRoles = currentRoles.Where(r => r == "Professional" || r == "Secretary").ToList();
            if (removableRoles.Any())
            {
                await _userManager.RemoveFromRolesAsync(user, removableRoles);
            }
            if (!await _roleManager.RoleExistsAsync(request.Role))
            {
                await _roleManager.CreateAsync(new IdentityRole(request.Role));
            }
            await _userManager.AddToRoleAsync(user, request.Role);

            user.AllowedModules = string.Join(",", sanitizedModules);
            // P1 / TH2-14: Flag configurável apenas para Profissional (Secretária sempre vê Geral)
            user.RestrictToOwnPatients = request.Role == "Professional" && request.RestrictToOwnPatients;
            if (request.PhoneNumber != null)
            {
                user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
            }
            await _userManager.UpdateAsync(user);

            await _auditLogService.LogSecurityActionAsync("TeamPermissionsUpdated", user.Id,
                $"Permissões atualizadas para {user.Email}: Cargo={request.Role}, RestritoPropriosPacientes={user.RestrictToOwnPatients}, Módulos=[{user.AllowedModules}].");

            return Ok(new
            {
                Message = "Permissões atualizadas com sucesso! As alterações entram em vigor no próximo acesso do colaborador.",
                Role = request.Role,
                RestrictToOwnPatients = user.RestrictToOwnPatients,
                PhoneNumber = user.PhoneNumber,
                AllowedModules = sanitizedModules
            });
        }

        [Authorize(Roles = "Admin,Professional,Secretary")]
        [HttpGet("team/quota")]
        public async Task<IActionResult> GetTeamQuota()
        {
            var tenantId = _currentUserService.TenantId;
            var tenant = await _context.Tenants.FindAsync(tenantId);
            if (tenant == null)
                return NotFound("Tenant não encontrada.");

            var currentUsersCount = await _userManager.Users.CountAsync(u => u.TenantId == tenantId);
            var maxUsers = tenant.MaxUsers > 0 
                ? tenant.MaxUsers 
                : PetFlow.Shared.Constants.SubscriptionPlans.GetDefaultMaxUsers(tenant.SubscriptionPlan);

            return Ok(new TeamQuotaDto
            {
                CurrentUsersCount = currentUsersCount,
                MaxUsers = maxUsers,
                CanInvite = currentUsersCount < maxUsers,
                SubscriptionPlan = tenant.SubscriptionPlan ?? "Free"
            });
        }

        [Authorize(Roles = "Admin")]
        [HttpDelete("team/{id}")]
        public async Task<IActionResult> DeleteMember(string id)
        {
            var tenantId = _currentUserService.TenantId;
            var user = await _userManager.Users.Include(u => u.Tenant).FirstOrDefaultAsync(u => u.Id == id);

            if (user == null || user.TenantId != tenantId)
            {
                return NotFound("Usuário não encontrado.");
            }

            var currentUserId = _userManager.GetUserId(User);
            if (user.Id == currentUserId)
            {
                return BadRequest("Você não pode excluir sua própria conta por aqui.");
            }

            // Check if user is Admin
            if (await _userManager.IsInRoleAsync(user, "Admin"))
            {
                var tenant = await _context.Tenants.FindAsync(tenantId);
                if (tenant != null)
                {
                    tenant.Active = false;
                    await _context.SaveChangesAsync();
                }
                
                return Ok(new { Message = "Conta (Tenant) inativada com sucesso. O acesso foi bloqueado." });
            }

            // Regular member deletion
            var result = await _userManager.DeleteAsync(user);
            if (!result.Succeeded)
            {
                return BadRequest(result.Errors);
            }

            return Ok(new { Message = "Membro removido com sucesso." });
        }

        [Authorize(Roles = "Admin")]
        [HttpPost("invite")]
        public async Task<IActionResult> Invite([FromBody] InviteRequest request)
        {
            if (!ModelState.IsValid)
            {
                var errors = string.Join("; ", ModelState.Values
                                        .SelectMany(x => x.Errors)
                                        .Select(x => x.ErrorMessage));
                _logger.LogWarning("[Auth] Erro de validação no convite de equipe: {Errors}", errors);
                return BadRequest(ModelState);
            }

            var existingUser = await _userManager.FindByEmailAsync(request.Email);
            if (existingUser != null)
                return BadRequest("Este email já está cadastrado no sistema.");

            // Validar Role
            if (request.Role != "Professional" && request.Role != "Secretary")
                return BadRequest("Cargo inválido. Use 'Professional' ou 'Secretary'.");

            var tenant = await _context.Tenants.FindAsync(_currentUserService.TenantId);
            if (tenant == null)
                return BadRequest("Tenant não encontrada.");

            // Contar usuários atuais (incluindo o que está sendo convidado)
            var currentUsersCount = await _userManager.Users.CountAsync(u => u.TenantId == tenant.Id);
            var maxUsers = tenant.MaxUsers > 0 
                ? tenant.MaxUsers 
                : PetFlow.Shared.Constants.SubscriptionPlans.GetDefaultMaxUsers(tenant.SubscriptionPlan);

            if (currentUsersCount >= maxUsers)
            {
                return StatusCode(403, $"Limite de usuários atingido ({maxUsers} no plano {tenant.SubscriptionPlan ?? "atual"}). Faça um upgrade do seu plano para convidar mais membros.");
            }

            var newUser = new ApplicationUser
            {
                UserName = request.Email,
                Email = request.Email,
                FullName = request.FullName,
                TenantId = _currentUserService.TenantId,
                EmailConfirmed = false
            };

            var result = await _userManager.CreateAsync(newUser, Guid.NewGuid().ToString() + "A1!");

            if (!result.Succeeded)
                return BadRequest(result.Errors);

            await _userManager.AddToRoleAsync(newUser, request.Role);

            try
            {
                var token = await _userManager.GeneratePasswordResetTokenAsync(newUser);
                var frontendUrl = _configuration["FrontendUrl"] ?? "http://localhost:5208";
                var link = $"{frontendUrl}/set-password?email={Uri.EscapeDataString(newUser.Email!)}&token={Uri.EscapeDataString(token)}";

                await _emailService.SendEmailAsync(newUser.Email!, $"Convite para {newUser.FullName} - PetFlow",
                    $@"
                    <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                        <h2 style='color: #2563eb;'>Você foi convidado!</h2>
                        <p>Olá <strong>{newUser.FullName}</strong>,</p>
                        <p>Você foi convidado para fazer parte da equipe no PetFlow como <strong>{request.Role}</strong>.</p>
                        <p>Para concluir seu cadastro e definir sua senha, clique no botão abaixo:</p>
                        <div style='text-align: center; margin: 30px 0;'>
                            <a href='{link}' style='background-color: #2563eb; color: white; padding: 12px 24px; text-decoration: none; border-radius: 6px; font-weight: bold;'>Aceitar Convite</a>
                        </div>
                        <p style='color: #666; font-size: 14px;'>Se o botão não funcionar, copie e cole o link: {link}</p>
                    </div>");
            }
            catch (Exception)
            {
                return StatusCode(500, "Usuário criado, mas erro ao enviar o convite por email.");
            }

            return Ok(new { Message = $"Convite enviado para {request.Email} com sucesso!" });
        }

        [HttpPost("reset-password")]
        public async Task<IActionResult> ResetPassword([FromBody] ResetPasswordRequest request)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var user = await _userManager.FindByEmailAsync(request.Email);
            if (user == null)
                return BadRequest("Usuário não encontrado.");

            var result = await _userManager.ResetPasswordAsync(user, request.Token, request.NewPassword);
            
            if (result.Succeeded)
            {
                if (!await _userManager.IsEmailConfirmedAsync(user))
                {
                    user.EmailConfirmed = true;
                    await _userManager.UpdateAsync(user);
                }
                return Ok(new { Message = "Senha redefinida com sucesso!" });
            }

            return BadRequest(result.Errors);
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("tenants")]
        public async Task<IActionResult> GetTenants()
        {
            var rawTenants = await _context.Tenants
                .OrderByDescending(t => t.CreatedAt)
                .ToListAsync();

            // TH2-19: Métricas agregadas por estúdio (zero N+1)
            var activePatientsByTenant = await _context.Patients
                .IgnoreQueryFilters()
                .Where(p => !p.IsDeleted && p.Active)
                .GroupBy(p => p.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.TenantId, x => x.Count);

            var appointmentsByTenant = await _context.Appointments
                .IgnoreQueryFilters()
                .GroupBy(a => a.TenantId)
                .Select(g => new { TenantId = g.Key, Count = g.Count(), LastStart = g.Max(a => (DateTime?)a.Start) })
                .ToDictionaryAsync(x => x.TenantId, x => x);

            var lastAuditByTenant = await _context.AuditLogs
                .IgnoreQueryFilters()
                .Where(l => l.TenantId.HasValue)
                .GroupBy(l => l.TenantId!.Value)
                .Select(g => new { TenantId = g.Key, LastAt = g.Max(l => (DateTime?)l.Timestamp) })
                .ToDictionaryAsync(x => x.TenantId, x => x.LastAt);

            var tenants = rawTenants.Select(t =>
            {
                activePatientsByTenant.TryGetValue(t.Id, out var activePatients);
                appointmentsByTenant.TryGetValue(t.Id, out var apptInfo);
                lastAuditByTenant.TryGetValue(t.Id, out var lastAudit);

                DateTime? lastUsage = lastAudit;
                if (apptInfo?.LastStart != null && (!lastUsage.HasValue || apptInfo.LastStart > lastUsage))
                    lastUsage = apptInfo.LastStart;

                return new
                {
                    t.Id,
                    t.Name,
                    t.Document,
                    t.Phone,
                    t.Email,
                    t.Active,
                    t.MaxUsers,
                    t.SubscriptionPlan,
                    t.SubscriptionStatus,
                    t.SubscriptionDueDate,
                    t.CustomSubscriptionPrice,
                    t.DiscountPercentage,
                    t.DiscountUntil,
                    t.TrialStartDate,
                    t.TrialEndDate,
                    t.IsInQuarantine,
                    t.QuarantineStartedAt,
                    t.ScheduledDeletionDate,
                    t.QuarantineReason,
                    t.CreatedAt,
                    AppointmentsCount = apptInfo?.Count ?? 0,
                    ActivePatientsCount = activePatients,
                    LastActivityAt = lastUsage
                };
            }).ToList();

            return Ok(tenants);
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("impersonate/{tenantId}")]
        public async Task<IActionResult> Impersonate(Guid tenantId)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value 
                         ?? User.FindFirst("nameid")?.Value 
                         ?? User.FindFirst("sub")?.Value 
                         ?? _userManager.GetUserId(User);

            ApplicationUser? superAdmin = null;
            if (!string.IsNullOrEmpty(userId))
            {
                superAdmin = await _userManager.FindByIdAsync(userId);
            }

            if (superAdmin == null)
            {
                var email = User.FindFirst(ClaimTypes.Email)?.Value ?? User.FindFirst("email")?.Value;
                if (!string.IsNullOrEmpty(email))
                {
                    superAdmin = await _userManager.FindByEmailAsync(email);
                }
            }
            
            if (superAdmin == null)
            {
                return Forbid();
            }

            // Validação de role SuperAdmin (resiliente ao ClaimsPrincipal e ao UserManager)
            var isSuperAdmin = User.IsInRole("SuperAdmin") || await _userManager.IsInRoleAsync(superAdmin, "SuperAdmin");
            if (!isSuperAdmin)
            {
                return Forbid();
            }

            var tenant = await _context.Tenants.IgnoreQueryFilters().FirstOrDefaultAsync(t => t.Id == tenantId);
            if (tenant == null)
            {
                return NotFound("Estúdio não encontrado no sistema.");
            }

            // Busca o usuário gestor do estúdio (Admin do tenant) ou o primeiro usuário da clínica
            var tenantUsers = await _userManager.Users.Where(u => u.TenantId == tenantId).ToListAsync();
            ApplicationUser? targetStudioUser = null;
            foreach (var u in tenantUsers)
            {
                if (await _userManager.IsInRoleAsync(u, "Admin"))
                {
                    targetStudioUser = u;
                    break;
                }
            }
            targetStudioUser ??= tenantUsers.FirstOrDefault();

            // Criamos um token especial com dupla identidade (RFC 8693):
            // O NameIdentifier continua sendo o ID do SuperAdmin (para integridade e não-repúdio pericial),
            // mas injetamos as claims da identidade delegada do gestor do estúdio.
            var token = await GenerateJwtToken(superAdmin, tenantId, targetStudioUser);

            await _auditLogService.LogSecurityActionAsync("SupportImpersonateStart", tenantId.ToString(), 
                $"SuperAdmin '{superAdmin.Email}' iniciou sessão de suporte na clínica '{tenant.Name}'. Usuário delegado: '{targetStudioUser?.Email ?? "Nenhum"}'");

            var displayEmail = targetStudioUser?.Email ?? tenant.Email ?? superAdmin.Email ?? "";
            var displayName = targetStudioUser?.FullName ?? targetStudioUser?.UserName ?? tenant.Name;

            return Ok(new LoginResponse
            {
                Token = token,
                Email = displayEmail,
                FullName = $"{displayName} (Suporte: {tenant.Name})",
                Roles = new List<string> { "SuperAdmin", "Admin" } // Damos Admin temporário para ele poder ver tudo lá dentro
            });
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("tenants/{id}/saas")]
        public async Task<IActionResult> UpdateTenantSaaS(Guid id, [FromBody] TenantDto dto)
        {
            var tenant = await _context.Tenants.FindAsync(id);
            if (tenant == null) return NotFound();

            tenant.MaxUsers = dto.MaxUsers;
            tenant.SubscriptionPlan = dto.SubscriptionPlan;
            tenant.SubscriptionStatus = dto.SubscriptionStatus;
            tenant.SubscriptionDueDate = dto.SubscriptionDueDate;
            tenant.Active = dto.Active;
            
            tenant.CustomSubscriptionPrice = dto.CustomSubscriptionPrice;
            tenant.DiscountPercentage = dto.DiscountPercentage;
            tenant.DiscountUntil = dto.DiscountUntil;
            tenant.TrialStartDate = dto.TrialStartDate;
            tenant.TrialEndDate = dto.TrialEndDate;

            await _context.SaveChangesAsync();
            return Ok();
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("tenants/{id}/quarantine")]
        public async Task<IActionResult> QuarantineTenant(Guid id, [FromBody] QuarantineTenantRequest? request)
        {
            var tenant = await _context.Tenants.FindAsync(id);
            if (tenant == null) return NotFound(new { Message = "Estúdio não encontrado." });

            tenant.IsInQuarantine = true;
            tenant.Active = false;
            tenant.QuarantineStartedAt = DateTime.UtcNow;
            tenant.ScheduledDeletionDate = DateTime.UtcNow.AddDays(30);
            tenant.QuarantineReason = request?.Reason;

            await _context.SaveChangesAsync();

            var now = DateTime.UtcNow;
            await _context.Users.Where(u => u.TenantId == id)
                               .ExecuteUpdateAsync(u => u.SetProperty(user => user.ForceLogoutBefore, now));

            var currentUserName = User.FindFirst(ClaimTypes.Name)?.Value ?? "SuperAdmin";
            await _auditLogService.LogSecurityActionAsync("TenantQuarantine", null, 
                $"Estúdio '{tenant.Name}' colocado em quarentena de 30 dias (Passo 1). Expurgamento agendado para {tenant.ScheduledDeletionDate:dd/MM/yyyy}. Motivo: {request?.Reason ?? "Não informado"}.");

            return Ok(new { Message = $"Estúdio colocado em quarentena de 30 dias. Expurgo final agendado para {tenant.ScheduledDeletionDate:dd/MM/yyyy}." });
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("tenants/{id}/unquarantine")]
        public async Task<IActionResult> UnquarantineTenant(Guid id)
        {
            var tenant = await _context.Tenants.FindAsync(id);
            if (tenant == null) return NotFound(new { Message = "Estúdio não encontrado." });

            tenant.IsInQuarantine = false;
            tenant.Active = true;
            tenant.QuarantineStartedAt = null;
            tenant.ScheduledDeletionDate = null;
            tenant.QuarantineReason = null;

            await _context.SaveChangesAsync();

            await _auditLogService.LogSecurityActionAsync("TenantRestored", null, 
                $"Estúdio '{tenant.Name}' reativado e retirado da quarentena pelo SuperAdmin.");

            return Ok(new { Message = "Estúdio reativado com sucesso!" });
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("tenants/{id}/hard-delete")]
        public async Task<IActionResult> HardDeleteTenant(Guid id, [FromBody] HardDeleteTenantRequest request)
        {
            var tenant = await _context.Tenants.FindAsync(id);
            if (tenant == null) return NotFound(new { Message = "Estúdio não encontrado." });

            if (!tenant.IsInQuarantine)
            {
                return BadRequest(new { Message = "Trava de segurança: o estúdio deve primeiro ser colocado em quarentena (Passo 1) antes da exclusão permanente." });
            }

            var currentUserId = _userManager.GetUserId(User);
            var superAdmin = await _userManager.FindByIdAsync(currentUserId!);
            if (superAdmin == null || !await _userManager.CheckPasswordAsync(superAdmin, request.Password))
            {
                return BadRequest(new { Message = "Senha do SuperAdmin incorreta. Operação cancelada por segurança." });
            }

            var expectedPhrase = $"CONFIRMAR EXCLUSAO DE {tenant.Name}";
            if (!string.Equals(request.ConfirmationPhrase?.Trim(), expectedPhrase, StringComparison.OrdinalIgnoreCase))
            {
                return BadRequest(new { Message = $"Frase de confirmação inválida. Digite exatamente: \"{expectedPhrase}\"" });
            }

            // Exclusão em lote e em cascata dentro de transação explícita (Passo 2)
            // Ordem rigorosa de dependências relacionais: Folhas/Dependentes primeiro -> Intermediárias -> Raízes
            await using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // 1. Entidades Folhas com Foreign Keys para outras tabelas (Payments antes de Products/PatientPlans/Patients)
                await _context.EventRegistrations.IgnoreQueryFilters().Where(er => er.TenantId == id).ExecuteDeleteAsync();
                await _context.Payments.IgnoreQueryFilters().Where(p => p.TenantId == id).ExecuteDeleteAsync();
                await _context.Appointments.IgnoreQueryFilters().Where(a => a.TenantId == id).ExecuteDeleteAsync();
                await _context.Evolutions.IgnoreQueryFilters().Where(e => e.TenantId == id).ExecuteDeleteAsync();
                await _context.PatientContracts.IgnoreQueryFilters().Where(pc => pc.TenantId == id).ExecuteDeleteAsync();
                await _context.AnamnesisResponses.IgnoreQueryFilters().Where(ar => ar.TenantId == id).ExecuteDeleteAsync();
                await _context.AnamnesisTokens.IgnoreQueryFilters().Where(at => at.TenantId == id).ExecuteDeleteAsync();
                await _context.AppNotifications.IgnoreQueryFilters().Where(an => an.TenantId == id).ExecuteDeleteAsync();
                await _context.LgpdConsents.IgnoreQueryFilters().Where(lc => lc.TenantId == id).ExecuteDeleteAsync();

                // 2. Entidades intermediárias (desvinculadas das folhas acima)
                await _context.PatientPlans.IgnoreQueryFilters().Where(pp => pp.TenantId == id).ExecuteDeleteAsync();
                await _context.StudioEvents.IgnoreQueryFilters().Where(se => se.TenantId == id).ExecuteDeleteAsync();
                await _context.AnamnesisQuestions.IgnoreQueryFilters().Where(aq => aq.TenantId == id).ExecuteDeleteAsync();
                await _context.Products.IgnoreQueryFilters().Where(pr => pr.TenantId == id).ExecuteDeleteAsync();
                await _context.ServiceTypes.IgnoreQueryFilters().Where(st => st.TenantId == id).ExecuteDeleteAsync();

                // 3. Pacientes (todos os dependentes já foram removidos; possui FK para PartnerClinics)
                await _context.Patients.IgnoreQueryFilters().Where(p => p.TenantId == id).ExecuteDeleteAsync();

                // 4. Cadastros de apoio do estúdio
                await _context.PartnerClinics.IgnoreQueryFilters().Where(pc => pc.TenantId == id).ExecuteDeleteAsync();
                await _context.Plans.IgnoreQueryFilters().Where(p => p.TenantId == id).ExecuteDeleteAsync();
                await _context.BlockedDates.IgnoreQueryFilters().Where(b => b.TenantId == id).ExecuteDeleteAsync();
                await _context.MessageTemplates.IgnoreQueryFilters().Where(m => m.TenantId == id).ExecuteDeleteAsync();

                // 5. Integrações de Usuário, Agradecimentos, Notificações do Sistema e Logs
                await _context.UserIntegrations.IgnoreQueryFilters().Where(u => u.TenantId == id).ExecuteDeleteAsync();
                await _context.SystemNotificationAcknowledgments.IgnoreQueryFilters().Where(sna => sna.TenantId == id).ExecuteDeleteAsync();
                await _context.SystemNotifications.IgnoreQueryFilters().Where(sn => sn.TargetTenantId == id).ExecuteDeleteAsync();
                await _context.AiUsageLogs.IgnoreQueryFilters().Where(ai => ai.TenantId == id).ExecuteDeleteAsync();
                await _context.AuditLogs.IgnoreQueryFilters().Where(al => al.TenantId == id).ExecuteDeleteAsync();
                await _context.SystemExceptionLogs.IgnoreQueryFilters().Where(se => se.TenantId == id).ExecuteDeleteAsync();

                // 6. Usuários do estúdio (Identity Users)
                var tenantUsers = await _userManager.Users.Where(u => u.TenantId == id).ToListAsync();
                foreach (var user in tenantUsers)
                {
                    var deleteResult = await _userManager.DeleteAsync(user);
                    if (!deleteResult.Succeeded)
                    {
                        var errors = string.Join("; ", deleteResult.Errors.Select(e => e.Description));
                        throw new InvalidOperationException($"Falha ao remover usuário '{user.UserName}': {errors}");
                    }
                }

                // 7. Remoção da Tenant em si
                _context.Tenants.Remove(tenant);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Erro ao executar Hard Delete do Tenant {TenantId}: {Message}", id, ex.Message);
                return StatusCode(StatusCodes.Status500InternalServerError, new { Message = $"Falha na exclusão definitiva do estúdio: {ex.Message}" });
            }

            await _auditLogService.LogSecurityActionAsync("TenantHardDelete", null, 
                $"EXCLUSÃO PERMANENTE: Estúdio '{tenant.Name}' (ID: {id}) e todos os seus registros foram permanentemente destruídos pelo SuperAdmin {superAdmin.FullName}.");

            return Ok(new { Message = $"Estúdio '{tenant.Name}' e todos os seus dados foram permanentemente excluídos." });
        }

        private async Task<string> GenerateJwtToken(ApplicationUser user, Guid? overrideTenantId = null, ApplicationUser? delegatedStudioUser = null)
        {
            var jwtSettings = _configuration.GetSection("Jwt");
            var key = Encoding.ASCII.GetBytes(jwtSettings["Key"]!);
            var roles = await _userManager.GetRolesAsync(user);

            var safeEmail = user.Email ?? user.UserName ?? "admin@petflow.com";
            var safeName = !string.IsNullOrWhiteSpace(user.FullName) ? user.FullName : (user.UserName ?? "SuperAdmin");

            var effectiveTenantId = overrideTenantId ?? user.TenantId;
            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Email, safeEmail),
                new Claim(ClaimTypes.Name, safeName),
                new Claim("unique_name", safeName),
                new Claim("tenant_id", effectiveTenantId.HasValue ? effectiveTenantId.Value.ToString() : string.Empty),
                new Claim("is_impersonating", (overrideTenantId.HasValue).ToString()),
                new Claim(JwtRegisteredClaimNames.Iat, DateTimeOffset.UtcNow.ToUnixTimeSeconds().ToString()),
                new Claim(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
            };

            if (delegatedStudioUser != null)
            {
                claims.Add(new Claim("impersonated_user_id", delegatedStudioUser.Id));
                claims.Add(new Claim("impersonated_user_name", delegatedStudioUser.FullName ?? delegatedStudioUser.UserName ?? "Gestor do Estúdio"));
                if (!string.IsNullOrEmpty(delegatedStudioUser.Email))
                {
                    claims.Add(new Claim("impersonated_user_email", delegatedStudioUser.Email));
                }
                if (!string.IsNullOrEmpty(delegatedStudioUser.Nickname))
                {
                    claims.Add(new Claim("impersonated_user_nickname", delegatedStudioUser.Nickname));
                }
            }

            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }

            // Se estiver impostando e não tiver Admin na conta original, adicionamos para o suporte funcionar
            var effectiveRoles = roles.ToList();
            if (overrideTenantId.HasValue && !effectiveRoles.Contains("Admin"))
            {
                claims.Add(new Claim(ClaimTypes.Role, "Admin"));
                effectiveRoles.Add("Admin");
            }

            // TEAM-03: Injetar claims de módulos permitidos no JWT
            var allowedModules = PetFlow.Shared.Constants.StudioModules.ParseAllowedModules(user.AllowedModules, effectiveRoles);
            foreach (var module in allowedModules)
            {
                claims.Add(new Claim("module", module));
            }

            // P1 / TH2-14: Injetar flag de restrição aos próprios pacientes (nunca restringe Admin/SuperAdmin/Secretária)
            var isUnrestrictedRole = effectiveRoles.Any(r =>
                r.Equals("Admin", StringComparison.OrdinalIgnoreCase) ||
                r.Equals("SuperAdmin", StringComparison.OrdinalIgnoreCase) ||
                r.Equals("Secretary", StringComparison.OrdinalIgnoreCase));
            var restrictOwn = user.RestrictToOwnPatients && !isUnrestrictedRole;
            claims.Add(new Claim("restrict_own_patients", restrictOwn ? "true" : "false"));

            var tokenDescriptor = new SecurityTokenDescriptor
            {
                Subject = new ClaimsIdentity(claims),
                Expires = DateTime.UtcNow.AddHours(24),
                SigningCredentials = new SigningCredentials(new SymmetricSecurityKey(key), SecurityAlgorithms.HmacSha256Signature),
                Issuer = jwtSettings["Issuer"],
                Audience = jwtSettings["Audience"]
            };

            var tokenHandler = new JwtSecurityTokenHandler();
            var token = tokenHandler.CreateToken(tokenDescriptor);
            return tokenHandler.WriteToken(token);
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("force-logout-all")]
        public async Task<IActionResult> ForceLogoutAll()
        {
            var now = DateTime.UtcNow;
            await _context.Users.ExecuteUpdateAsync(u => u.SetProperty(user => user.ForceLogoutBefore, now));
            await _auditLogService.LogSecurityActionAsync("ForceLogoutAll", null, "SuperAdmin deslogou todos os usuários do sistema.");
            return Ok(new { Message = "Todos os usuários foram deslogados." });
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("force-logout-tenant/{tenantId}")]
        public async Task<IActionResult> ForceLogoutTenant(Guid tenantId)
        {
            var now = DateTime.UtcNow;
            await _context.Users.Where(u => u.TenantId == tenantId)
                               .ExecuteUpdateAsync(u => u.SetProperty(user => user.ForceLogoutBefore, now));
            await _auditLogService.LogSecurityActionAsync("ForceLogoutTenant", null, $"SuperAdmin deslogou todos os usuários da clínica {tenantId}.");
            return Ok(new { Message = "Usuários da clínica deslogados." });
        }

        #region Kit de Suporte Rápido & WhatsApp (ADM-10 & ADM-15)
        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("tenants/{tenantId}/support-users")]
        public async Task<IActionResult> GetTenantSupportUsers(Guid tenantId)
        {
            var tenant = await _context.Tenants.FindAsync(tenantId);
            if (tenant == null) return NotFound("Estúdio não encontrado.");

            var users = await _userManager.Users
                .Where(u => u.TenantId == tenantId)
                .ToListAsync();

            var list = new List<TenantSupportUserDto>();
            foreach (var user in users)
            {
                var roles = (await _userManager.GetRolesAsync(user)).ToList();
                var isLocked = await _userManager.IsLockedOutAsync(user);
                list.Add(new TenantSupportUserDto
                {
                    Id = user.Id,
                    Email = user.Email ?? "",
                    FullName = user.FullName,
                    PhoneNumber = user.PhoneNumber ?? tenant.Phone,
                    EmailConfirmed = user.EmailConfirmed,
                    IsLockedOut = isLocked,
                    Roles = roles
                });
            }

            return Ok(list);
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("tenants/{tenantId}/generate-support-reset-link")]
        public async Task<IActionResult> GenerateSupportResetLink(Guid tenantId, [FromQuery] string? userId = null)
        {
            var tenant = await _context.Tenants.FindAsync(tenantId);
            if (tenant == null) return NotFound("Estúdio não encontrado.");

            ApplicationUser? targetUser = null;
            if (!string.IsNullOrWhiteSpace(userId))
            {
                targetUser = await _userManager.FindByIdAsync(userId);
            }
            else
            {
                var users = await _userManager.Users.Where(u => u.TenantId == tenantId).ToListAsync();
                foreach (var u in users)
                {
                    if (await _userManager.IsInRoleAsync(u, "Admin"))
                    {
                        targetUser = u;
                        break;
                    }
                }
                targetUser ??= users.FirstOrDefault();
            }

            if (targetUser == null)
            {
                return BadRequest("Nenhum usuário encontrado para este estúdio.");
            }

            var token = await _userManager.GeneratePasswordResetTokenAsync(targetUser);
            var frontendUrl = _configuration["FrontendUrl"] ?? "http://localhost:5208";
            var resetLink = $"{frontendUrl}/reset-password?email={Uri.EscapeDataString(targetUser.Email!)}&token={Uri.EscapeDataString(token)}";

            var suggestedMsg = $"Olá {targetUser.FullName}! Aqui é o suporte do PetFlow. " +
                               $"Conforme solicitado, geramos seu link seguro de acesso/redefinição de senha: {resetLink} " +
                               $"(Válido por 24 horas).";

            await _auditLogService.LogSecurityActionAsync("GenerateSupportResetLink", tenantId.ToString(), 
                $"SuperAdmin gerou magic reset link para usuário '{targetUser.Email}' do estúdio '{tenant.Name}'.");

            return Ok(new SupportResetLinkDto
            {
                UserId = targetUser.Id,
                Email = targetUser.Email!,
                FullName = targetUser.FullName,
                PhoneNumber = targetUser.PhoneNumber ?? tenant.Phone,
                ResetLink = resetLink,
                SuggestedWhatsAppMessage = suggestedMsg
            });
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("tenants/{tenantId}/users/{userId}/confirm-email-manual")]
        public async Task<IActionResult> ConfirmUserEmailManual(Guid tenantId, string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null || user.TenantId != tenantId) return NotFound("Usuário não encontrado.");

            user.EmailConfirmed = true;
            await _userManager.UpdateAsync(user);

            await _auditLogService.LogSecurityActionAsync("ConfirmUserEmailManual", tenantId.ToString(), 
                $"SuperAdmin confirmou manualmente o e-mail do usuário '{user.Email}'.");

            return Ok(new { Message = $"E-mail de {user.FullName} confirmado com sucesso!" });
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("tenants/{tenantId}/users/{userId}/unlock-account")]
        public async Task<IActionResult> UnlockUserAccount(Guid tenantId, string userId)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null || user.TenantId != tenantId) return NotFound("Usuário não encontrado.");

            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);

            await _auditLogService.LogSecurityActionAsync("UnlockUserAccount", tenantId.ToString(), 
                $"SuperAdmin desbloqueou o acesso do usuário '{user.Email}'.");

            return Ok(new { Message = $"Conta de {user.FullName} desbloqueada com sucesso!" });
        }
        #endregion
    }
}
