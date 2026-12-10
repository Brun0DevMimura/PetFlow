using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;
using PetFlow.Shared.DTOs.Compliance;

namespace PetFlow.Api.Controllers
{
    /// <summary>
    /// Onda 4 — Compliance Jurídico & Forense:
    /// SEC-04 (Termo LGPD), CTR-01 (Assinatura Eletrônica de Contratos),
    /// ADM-07 (Prontuário 360° & Auditoria Completa do Paciente) e ADM-19 (Exportação LGPD ZIP por Clínica).
    /// </summary>
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ComplianceController : ControllerBase
    {
        private readonly PetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;
        private readonly IAuditLogService _auditLogService;

        public ComplianceController(
            PetFlowDbContext context,
            ICurrentUserService currentUserService,
            IAuditLogService auditLogService)
        {
            _context = context;
            _currentUserService = currentUserService;
            _auditLogService = auditLogService;
        }

        // ==================== SEC-04: TERMO LGPD ====================

        [HttpGet("lgpd/status")]
        public async Task<ActionResult<LgpdStatusDto>> GetLgpdStatus()
        {
            var userId = _currentUserService.UserId;
            if (string.IsNullOrWhiteSpace(userId))
                return Ok(new LgpdStatusDto { HasAccepted = false });

            var latest = await _context.LgpdConsents
                .AsNoTracking()
                .Where(c => c.UserId == userId || c.PatientId == null)
                .OrderByDescending(c => c.AcceptedAt)
                .FirstOrDefaultAsync();

            return Ok(new LgpdStatusDto
            {
                HasAccepted = latest != null,
                AcceptedAt = latest?.AcceptedAt,
                TermVersion = latest?.TermVersion
            });
        }

        [HttpGet("lgpd/consents")]
        public async Task<ActionResult<List<LgpdConsentDto>>> GetLgpdConsents([FromQuery] Guid? patientId = null)
        {
            var query = _context.LgpdConsents.AsNoTracking().AsQueryable();
            if (patientId.HasValue)
            {
                query = query.Where(c => c.PatientId == patientId.Value);
            }

            var items = await query
                .OrderByDescending(c => c.AcceptedAt)
                .Select(c => new LgpdConsentDto
                {
                    Id = c.Id,
                    PatientId = c.PatientId,
                    UserId = c.UserId,
                    SubjectName = c.SubjectName,
                    TermVersion = c.TermVersion,
                    AcceptedAt = c.AcceptedAt,
                    SignatureHash = c.SignatureHash
                })
                .ToListAsync();

            return Ok(items);
        }

        [HttpPost("lgpd/accept")]
        public async Task<ActionResult<LgpdConsentDto>> AcceptLgpd([FromBody] AcceptLgpdRequest request)
        {
            var now = DateTime.UtcNow;
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString() ?? "unknown";
            var userId = request.PatientId.HasValue ? null : _currentUserService.UserId;
            var subjectName = request.SubjectName;

            if (request.PatientId.HasValue && string.IsNullOrWhiteSpace(subjectName))
            {
                var patient = await _context.Patients.FirstOrDefaultAsync(p => p.Id == request.PatientId.Value);
                if (patient == null) return NotFound("Paciente não encontrado.");
                subjectName = patient.FullName;
            }
            if (string.IsNullOrWhiteSpace(subjectName))
            {
                subjectName = User.Identity?.Name ?? "Profissional PetFlow";
            }

            var payload = $"{_currentUserService.TenantId}|{request.PatientId}|{userId}|{subjectName}|{request.TermVersion}|{now:O}|{ip}";
            var hash = ComputeSha256(payload);

            var consent = new LgpdConsent
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUserService.TenantId,
                PatientId = request.PatientId,
                UserId = userId,
                SubjectName = subjectName,
                TermVersion = string.IsNullOrWhiteSpace(request.TermVersion) ? "1.0" : request.TermVersion,
                AcceptedAt = now,
                IpAddress = ip,
                SignatureHash = hash
            };

            _context.LgpdConsents.Add(consent);
            await _context.SaveChangesAsync();
            await _auditLogService.LogActionAsync("LgpdAccept", "LgpdConsent", consent.Id.ToString(),
                $"Aceite do Termo LGPD v{consent.TermVersion} registrado para '{subjectName}'.");

            return Ok(new LgpdConsentDto
            {
                Id = consent.Id,
                PatientId = consent.PatientId,
                UserId = consent.UserId,
                SubjectName = consent.SubjectName,
                TermVersion = consent.TermVersion,
                AcceptedAt = consent.AcceptedAt,
                SignatureHash = consent.SignatureHash
            });
        }

        // ==================== CTR-01: CONTRATOS ELETRÔNICOS ====================

        [HttpGet("contracts")]
        public async Task<ActionResult<List<PatientContractDto>>> GetContracts([FromQuery] Guid? patientId = null)
        {
            var query = _context.PatientContracts
                .AsNoTracking()
                .Include(c => c.Patient)
                .AsQueryable();

            if (patientId.HasValue)
            {
                query = query.Where(c => c.PatientId == patientId.Value);
            }

            var list = await query
                .OrderByDescending(c => c.SignedAt)
                .Select(c => new PatientContractDto
                {
                    Id = c.Id,
                    PatientId = c.PatientId,
                    PatientName = c.Patient != null ? c.Patient.FullName : c.SignerName,
                    Title = c.Title,
                    ContractBody = c.ContractBody,
                    SignatureDataUrl = c.SignatureDataUrl,
                    SignerName = c.SignerName,
                    SignerCpf = c.SignerCpf,
                    DocumentHashSha256 = c.DocumentHashSha256,
                    SignedIp = c.SignedIp,
                    SignedUserAgent = c.SignedUserAgent,
                    SignedDeviceInfo = c.SignedDeviceInfo,
                    SignedLatitude = c.SignedLatitude,
                    SignedLongitude = c.SignedLongitude,
                    LocationConsentStatus = c.LocationConsentStatus,
                    TemplateKey = c.TemplateKey,
                    Status = c.Status,
                    ExpiresAt = c.ExpiresAt,
                    SignedAt = c.SignedAt
                })
                .ToListAsync();

            return Ok(list);
        }

        /// <summary>
        /// P5 / TH2-20: Retorna os modelos de contrato salvos do estúdio (até 4 modelos editáveis).
        /// </summary>
        [HttpGet("contracts/templates")]
        public async Task<ActionResult<List<ContractTemplateDto>>> GetContractTemplates()
        {
            var list = await _context.ContractTemplates
                .AsNoTracking()
                .OrderBy(t => t.TemplateKey)
                .Select(t => new ContractTemplateDto
                {
                    Id = t.Id,
                    TemplateKey = t.TemplateKey,
                    Title = t.Title,
                    Body = t.Body,
                    DefaultExpirationDays = t.DefaultExpirationDays,
                    UpdatedAt = t.UpdatedAt
                })
                .ToListAsync();

            return Ok(list);
        }

        /// <summary>
        /// P5 / TH2-20: Salva ou atualiza um dos 4 modelos de contrato do estúdio.
        /// </summary>
        [HttpPut("contracts/templates")]
        public async Task<ActionResult<ContractTemplateDto>> SaveContractTemplate([FromBody] SaveContractTemplateRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var validKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "pilates", "fisio", "homecare", "services" };
            var key = request.TemplateKey.Trim().ToLowerInvariant();
            if (!validKeys.Contains(key))
                return BadRequest("São permitidos até 4 modelos: pilates, fisio, homecare ou services.");

            var existing = await _context.ContractTemplates.FirstOrDefaultAsync(t => t.TemplateKey == key);
            if (existing == null)
            {
                existing = new ContractTemplate
                {
                    Id = Guid.NewGuid(),
                    TenantId = _currentUserService.TenantId,
                    TemplateKey = key,
                    Title = request.Title.Trim(),
                    Body = request.Body,
                    DefaultExpirationDays = Math.Clamp(request.DefaultExpirationDays, 1, 60),
                    UpdatedAt = DateTime.UtcNow
                };
                _context.ContractTemplates.Add(existing);
            }
            else
            {
                existing.Title = request.Title.Trim();
                existing.Body = request.Body;
                existing.DefaultExpirationDays = Math.Clamp(request.DefaultExpirationDays, 1, 60);
                existing.UpdatedAt = DateTime.UtcNow;
            }

            await _context.SaveChangesAsync();
            await _auditLogService.LogActionAsync("ContractTemplateSaved", "ContractTemplate", existing.Id.ToString(),
                $"Modelo de contrato '{existing.TemplateKey}' salvo.");

            return Ok(new ContractTemplateDto
            {
                Id = existing.Id,
                TemplateKey = existing.TemplateKey,
                Title = existing.Title,
                Body = existing.Body,
                DefaultExpirationDays = existing.DefaultExpirationDays,
                UpdatedAt = existing.UpdatedAt
            });
        }

        [HttpPost("contracts/sign")]
        public async Task<ActionResult<PatientContractDto>> SignContract([FromBody] SignContractRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);
            if (!request.SignatureDataUrl.StartsWith("data:image/", StringComparison.OrdinalIgnoreCase))
                return BadRequest("Assinatura digital inválida.");

            if (string.IsNullOrWhiteSpace(request.SignatureDataUrl) ||
                !request.SignatureDataUrl.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase) ||
                request.SignatureDataUrl.Length < 500 ||
                request.SignatureDataUrl.Length > 600_000)
            {
                return BadRequest(new { Message = "Assinatura inválida ou vazia. Desenhe a assinatura no campo indicado antes de enviar." });
            }

            var patient = await _context.Patients.FirstOrDefaultAsync(p => p.Id == request.PatientId);
            if (patient == null) return NotFound("Paciente não encontrado.");

            var now = DateTime.UtcNow;
            var forwardedIp = HttpContext.Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',').FirstOrDefault()?.Trim();
            var ip = !string.IsNullOrWhiteSpace(forwardedIp) ? forwardedIp : (HttpContext.Connection.RemoteIpAddress?.ToString() ?? "desconhecido");
            var userAgent = HttpContext.Request.Headers["User-Agent"].ToString();
            if (userAgent.Length > 500) userAgent = userAgent[..500];

            var hashInput = $"{_currentUserService.TenantId}|{patient.Id}|{request.Title}|{request.ContractBody}|{request.SignerName}|{request.SignerCpf}|{ip}|{now:O}|{request.SignatureDataUrl.Length}";
            var hash = ComputeSha256(hashInput);

            PatientContract? contract = null;
            if (request.ExistingContractId.HasValue)
            {
                contract = await _context.PatientContracts.FirstOrDefaultAsync(c => c.Id == request.ExistingContractId.Value);
            }

            if (contract == null)
            {
                contract = new PatientContract
                {
                    Id = Guid.NewGuid(),
                    TenantId = _currentUserService.TenantId,
                    PatientId = patient.Id,
                    CreatedAt = now
                };
                _context.PatientContracts.Add(contract);
            }

            contract.Title = request.Title.Trim();
            contract.ContractBody = request.ContractBody;
            contract.SignatureDataUrl = request.SignatureDataUrl;
            contract.SignerName = request.SignerName.Trim();
            contract.SignerCpf = string.IsNullOrWhiteSpace(request.SignerCpf) ? patient.CPF : request.SignerCpf.Trim();
            contract.DocumentHashSha256 = hash;
            contract.SignedIp = ip;
            contract.SignedUserAgent = userAgent;
            contract.SignedDeviceInfo = request.DeviceInfo;
            contract.SignedLatitude = request.Latitude;
            contract.SignedLongitude = request.Longitude;
            contract.LocationConsentStatus = request.LocationConsentStatus ?? "Unavailable";
            contract.TemplateKey = request.TemplateKey;
            contract.Status = "Signed";
            contract.ExpiresAt = now.AddDays(Math.Clamp(request.ExpirationDays, 1, 60));
            contract.SignedAt = now;

            await _context.SaveChangesAsync();
            await _auditLogService.LogActionAsync("ContractSigned", "PatientContract", contract.Id.ToString(),
                $"Contrato '{contract.Title}' assinado digitalmente por {contract.SignerName} (IP: {ip}, SHA-256: {hash[..16]}...).");

            return Ok(new PatientContractDto
            {
                Id = contract.Id,
                PatientId = contract.PatientId,
                PatientName = patient.FullName,
                Title = contract.Title,
                ContractBody = contract.ContractBody,
                SignatureDataUrl = contract.SignatureDataUrl,
                SignerName = contract.SignerName,
                SignerCpf = contract.SignerCpf,
                DocumentHashSha256 = contract.DocumentHashSha256,
                SignedIp = contract.SignedIp,
                SignedUserAgent = contract.SignedUserAgent,
                SignedDeviceInfo = contract.SignedDeviceInfo,
                SignedLatitude = contract.SignedLatitude,
                SignedLongitude = contract.SignedLongitude,
                LocationConsentStatus = contract.LocationConsentStatus,
                TemplateKey = contract.TemplateKey,
                Status = contract.Status,
                ExpiresAt = contract.ExpiresAt,
                SignedAt = contract.SignedAt
            });
        }

        // ==================== P6 / TH2-24: REPORTE DE PROBLEMAS & FILA NO PAINEL MASTER ====================

        [HttpDelete("contracts/templates/{templateKey}")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> DeleteContractTemplate(string templateKey)
        {
            var key = (templateKey ?? string.Empty).Trim().ToLowerInvariant();
            var existing = await _context.ContractTemplates.FirstOrDefaultAsync(t => t.TemplateKey == key);
            if (existing == null) return NotFound();

            _context.ContractTemplates.Remove(existing);
            await _context.SaveChangesAsync();
            await _auditLogService.LogActionAsync("ContractTemplateDeleted", "ContractTemplate", existing.Id.ToString(),
                $"Modelo customizado '{key}' removido (restaurado ao padrão).");
            return NoContent();
        }

        [HttpPost("contracts/create-link")]
        [Authorize(Roles = "Admin,SuperAdmin,Profissional")]
        public async Task<ActionResult<PublicContractLinkDto>> CreatePublicContractLink([FromBody] CreatePublicContractLinkRequest request)
        {
            var patient = await _context.Patients.FirstOrDefaultAsync(p => p.Id == request.PatientId);
            if (patient == null) return NotFound(new { Message = "Paciente não encontrado." });

            var tokenBytes = RandomNumberGenerator.GetBytes(24);
            var token = Convert.ToBase64String(tokenBytes).Replace("+", "-").Replace("/", "_").TrimEnd('=');
            var now = DateTime.UtcNow;
            var expiresAt = now.AddDays(Math.Clamp(request.ExpirationDays, 1, 60));

            var contract = new PatientContract
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUserService.TenantId,
                PatientId = patient.Id,
                Title = request.Title.Trim(),
                ContractBody = request.Body.Trim(),
                TemplateKey = request.TemplateKey.Trim().ToLowerInvariant(),
                Status = "Pending",
                PublicToken = token,
                ExpiresAt = expiresAt,
                CreatedAt = now
            };

            _context.PatientContracts.Add(contract);
            await _context.SaveChangesAsync();

            await _auditLogService.LogActionAsync("ContractLinkCreated", "PatientContract", contract.Id.ToString(),
                $"Link público de assinatura gerado para '{patient.FullName}' (expira em {expiresAt:dd/MM/yyyy}).");

            return Ok(new PublicContractLinkDto
            {
                ContractId = contract.Id,
                PublicToken = token,
                ExpiresAt = expiresAt
            });
        }

        [HttpGet("contracts/public/{token}")]
        [AllowAnonymous]
        public async Task<ActionResult<PublicContractViewDto>> GetPublicContract(string token)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length < 16 || token.Length > 64)
                return NotFound(new { Message = "Link de contrato inválido." });

            var contract = await _context.PatientContracts
                .IgnoreQueryFilters()
                .AsNoTracking()
                .Include(c => c.Patient)
                .FirstOrDefaultAsync(c => c.PublicToken == token);

            if (contract == null)
                return NotFound(new { Message = "Contrato não encontrado ou link inválido." });

            var status = contract.Status;
            if (status == "Pending" && contract.ExpiresAt.HasValue && contract.ExpiresAt.Value < DateTime.UtcNow)
                status = "Expired";

            var clinicName = await _context.Tenants
                .AsNoTracking()
                .Where(t => t.Id == contract.TenantId)
                .Select(t => t.Name)
                .FirstOrDefaultAsync() ?? "Clínica PetFlow";

            return Ok(new PublicContractViewDto
            {
                ClinicName = clinicName,
                PatientName = contract.Patient?.FullName ?? "Paciente",
                Title = contract.Title,
                Body = contract.ContractBody,
                Status = status,
                ExpiresAt = contract.ExpiresAt,
                SignedAt = status == "Signed" ? contract.SignedAt : null,
                DocumentHashSha256 = status == "Signed" ? contract.DocumentHashSha256 : null
            });
        }

        [HttpPost("contracts/public/{token}/sign")]
        [AllowAnonymous]
        public async Task<ActionResult<PublicContractViewDto>> SignPublicContract(string token, [FromBody] SignPublicContractRequest request)
        {
            if (string.IsNullOrWhiteSpace(token) || token.Length < 16 || token.Length > 64)
                return NotFound(new { Message = "Link de contrato inválido." });

            if (string.IsNullOrWhiteSpace(request.SignatureDataUrl) ||
                !request.SignatureDataUrl.StartsWith("data:image/png;base64,", StringComparison.OrdinalIgnoreCase) ||
                request.SignatureDataUrl.Length < 500 ||
                request.SignatureDataUrl.Length > 600_000)
            {
                return BadRequest(new { Message = "Desenhe sua assinatura no campo indicado antes de confirmar." });
            }

            var contract = await _context.PatientContracts
                .IgnoreQueryFilters()
                .Include(c => c.Patient)
                .FirstOrDefaultAsync(c => c.PublicToken == token);

            if (contract == null)
                return NotFound(new { Message = "Contrato não encontrado." });

            if (contract.Status == "Signed")
                return BadRequest(new { Message = "Este contrato já foi assinado." });

            if (contract.Status == "Revoked")
                return BadRequest(new { Message = "Este contrato foi cancelado pela clínica." });

            if (contract.ExpiresAt.HasValue && contract.ExpiresAt.Value < DateTime.UtcNow)
                return BadRequest(new { Message = "Este link de assinatura expirou. Solicite um novo link à clínica." });

            var now = DateTime.UtcNow;
            var ip = HttpContext.Connection.RemoteIpAddress?.ToString();
            var userAgent = Request.Headers.UserAgent.ToString();
            if (userAgent.Length > 500) userAgent = userAgent[..500];

            var hashInput = $"{contract.TenantId}|{contract.PatientId}|{contract.Title}|{contract.ContractBody}|{request.SignerName}|{request.SignerCpf}|{now:O}";
            var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(hashInput))).ToLowerInvariant();

            contract.SignerName = request.SignerName.Trim();
            contract.SignerCpf = request.SignerCpf.Trim();
            contract.SignatureDataUrl = request.SignatureDataUrl;
            contract.DocumentHashSha256 = hash;
            contract.SignedIp = ip;
            contract.SignedUserAgent = userAgent;
            contract.SignedDeviceInfo = request.DeviceInfo?.Length > 200 ? request.DeviceInfo[..200] : request.DeviceInfo;
            contract.SignedLatitude = request.Latitude;
            contract.SignedLongitude = request.Longitude;
            contract.LocationConsentStatus = request.LocationConsentStatus ?? "Unavailable";
            contract.Status = "Signed";
            contract.SignedAt = now;

            await _context.SaveChangesAsync();

            var clinicName = await _context.Tenants
                .AsNoTracking()
                .Where(t => t.Id == contract.TenantId)
                .Select(t => t.Name)
                .FirstOrDefaultAsync() ?? "Clínica PetFlow";

            return Ok(new PublicContractViewDto
            {
                ClinicName = clinicName,
                PatientName = contract.Patient?.FullName ?? "Paciente",
                Title = contract.Title,
                Body = contract.ContractBody,
                Status = contract.Status,
                ExpiresAt = contract.ExpiresAt,
                SignedAt = contract.SignedAt,
                DocumentHashSha256 = contract.DocumentHashSha256
            });
        }

        [HttpPost("contracts/{id:guid}/revoke")]
        [Authorize(Roles = "Admin,SuperAdmin")]
        public async Task<IActionResult> RevokeContract(Guid id, [FromBody] RevokeContractRequest request)
        {
            var contract = await _context.PatientContracts.FirstOrDefaultAsync(c => c.Id == id);
            if (contract == null) return NotFound();

            contract.Status = "Revoked";
            contract.RevokedAt = DateTime.UtcNow;
            contract.RevocationReason = request.Reason.Trim();
            await _context.SaveChangesAsync();

            await _auditLogService.LogActionAsync("ContractRevoked", "PatientContract", contract.Id.ToString(),
                $"Contrato '{contract.Title}' revogado. Motivo: {contract.RevocationReason}");

            return Ok(new { Message = "Contrato revogado com registro de auditoria." });
        }

        [HttpPost("bug-reports")]
        public async Task<ActionResult<BugReportDto>> CreateBugReport([FromBody] CreateBugReportRequest request)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var severity = (request.Severity ?? "Medio").Trim();
            var rank = severity.ToLowerInvariant() switch
            {
                "critico" or "crítico" => 1,
                "alto" => 2,
                "medio" or "médio" => 3,
                _ => 4
            };
            var normalizedSeverity = rank switch
            {
                1 => "Critico",
                2 => "Alto",
                3 => "Medio",
                _ => "Baixo"
            };

            var tenant = await _context.Tenants.AsNoTracking().FirstOrDefaultAsync(t => t.Id == _currentUserService.TenantId);
            var user = await _context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == _currentUserService.UserId);

            var report = new BugReport
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUserService.TenantId,
                TenantName = tenant?.Name ?? "Estúdio",
                UserId = _currentUserService.UserId ?? "unknown",
                UserName = user?.FullName ?? User.Identity?.Name ?? "Usuário",
                UserEmail = user?.Email,
                UserPhone = user?.PhoneNumber ?? tenant?.Phone,
                Title = request.Title.Trim(),
                Description = request.Description.Trim(),
                Severity = normalizedSeverity,
                SeverityRank = rank,
                Status = "Aberto",
                CurrentRoute = request.CurrentRoute,
                DeviceInfo = request.DeviceInfo ?? HttpContext.Request.Headers["User-Agent"].ToString(),
                CreatedAt = DateTime.UtcNow
            };

            _context.BugReports.Add(report);
            await _context.SaveChangesAsync();

            return Ok(MapBugReport(report));
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("bug-reports")]
        public async Task<ActionResult<List<BugReportDto>>> GetBugReportsQueue([FromQuery] string? status = null)
        {
            var query = _context.BugReports.IgnoreQueryFilters().AsNoTracking().AsQueryable();
            if (!string.IsNullOrWhiteSpace(status) && !status.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(b => b.Status == status);
            }

            var items = await query
                .OrderBy(b => b.Status == "Resolvido" ? 1 : 0)
                .ThenBy(b => b.SeverityRank)
                .ThenByDescending(b => b.CreatedAt)
                .Take(200)
                .ToListAsync();

            return Ok(items.Select(MapBugReport).ToList());
        }

        [Authorize(Roles = "SuperAdmin")]
        [HttpPatch("bug-reports/{id:guid}")]
        public async Task<ActionResult<BugReportDto>> UpdateBugReportStatus(Guid id, [FromBody] UpdateBugReportStatusRequest request)
        {
            var report = await _context.BugReports.IgnoreQueryFilters().FirstOrDefaultAsync(b => b.Id == id);
            if (report == null) return NotFound("Reporte não encontrado.");

            report.Status = request.Status;
            report.ResolutionNotes = request.ResolutionNotes;
            report.ResolvedAt = request.Status == "Resolvido" ? DateTime.UtcNow : null;

            await _context.SaveChangesAsync();
            return Ok(MapBugReport(report));
        }

        private static BugReportDto MapBugReport(BugReport b) => new()
        {
            Id = b.Id,
            TenantId = b.TenantId,
            TenantName = b.TenantName,
            UserName = b.UserName,
            UserEmail = b.UserEmail,
            UserPhone = b.UserPhone,
            Title = b.Title,
            Description = b.Description,
            Severity = b.Severity,
            SeverityRank = b.SeverityRank,
            Status = b.Status,
            CurrentRoute = b.CurrentRoute,
            DeviceInfo = b.DeviceInfo,
            ResolutionNotes = b.ResolutionNotes,
            CreatedAt = b.CreatedAt,
            ResolvedAt = b.ResolvedAt
        };

        // ==================== ADM-07: PRONTUÁRIO 360° & AUDITORIA ====================

        [HttpGet("patient-360/{patientId:guid}")]
        public async Task<ActionResult<Patient360Dto>> GetPatient360(Guid patientId, [FromQuery] string? category = null, [FromQuery] string? action = null)
        {
            var isSuperAdmin = User.IsInRole("SuperAdmin");
            var patientQuery = isSuperAdmin
                ? _context.Patients.IgnoreQueryFilters().AsNoTracking()
                : _context.Patients.AsNoTracking();

            var patient = await patientQuery.FirstOrDefaultAsync(p => p.Id == patientId);
            if (patient == null) return NotFound("Paciente não encontrado.");

            var tenantId = patient.TenantId;
            var timeline = new List<Patient360TimelineItemDto>();

            var appointments = await _context.Appointments.IgnoreQueryFilters().AsNoTracking()
                .Where(a => a.TenantId == tenantId && a.PatientId == patientId)
                .ToListAsync();
            foreach (var a in appointments)
            {
                timeline.Add(new Patient360TimelineItemDto
                {
                    Timestamp = a.Start,
                    Category = "Appointment",
                    Action = a.Status.ToString(),
                    Title = $"Agendamento ({a.Status})",
                    Details = $"{a.Start:dd/MM/yyyy HH:mm} - {a.End:HH:mm}" + (a.IsHomeCare ? " [Home Care]" : "") + (string.IsNullOrWhiteSpace(a.Notes) ? "" : $" • {a.Notes}")
                });
            }

            var evolutions = await _context.Evolutions.IgnoreQueryFilters().AsNoTracking()
                .Where(e => e.TenantId == tenantId && e.PatientId == patientId)
                .ToListAsync();
            foreach (var e in evolutions)
            {
                timeline.Add(new Patient360TimelineItemDto
                {
                    Timestamp = e.Date,
                    Category = "Evolution",
                    Action = "EvolutionRecorded",
                    Title = "Evolução Clínica",
                    Details = e.Content.Length > 180 ? e.Content[..180] + "..." : e.Content
                });
            }

            var payments = await _context.Payments.IgnoreQueryFilters().AsNoTracking()
                .Where(p => p.TenantId == tenantId && p.PatientId == patientId)
                .ToListAsync();
            foreach (var p in payments)
            {
                timeline.Add(new Patient360TimelineItemDto
                {
                    Timestamp = p.PaidAt ?? p.DueDate,
                    Category = "Payment",
                    Action = p.Status.ToString(),
                    Title = $"Financeiro ({p.Category} — {p.Status})",
                    Details = $"R$ {p.Amount:N2} • Venc: {p.DueDate:dd/MM/yyyy}" + (string.IsNullOrWhiteSpace(p.Description) ? "" : $" • {p.Description}")
                });
            }

            var contracts = await _context.PatientContracts.IgnoreQueryFilters().AsNoTracking()
                .Where(c => c.TenantId == tenantId && c.PatientId == patientId)
                .ToListAsync();
            foreach (var c in contracts)
            {
                timeline.Add(new Patient360TimelineItemDto
                {
                    Timestamp = c.SignedAt,
                    Category = "Contract",
                    Action = "Signed",
                    Title = $"Contrato Assinado: {c.Title}",
                    Details = $"Assinado por {c.SignerName} • Hash SHA-256: {c.DocumentHashSha256[..Math.Min(16, c.DocumentHashSha256.Length)]}..."
                });
            }

            var consents = await _context.LgpdConsents.IgnoreQueryFilters().AsNoTracking()
                .Where(l => l.TenantId == tenantId && l.PatientId == patientId)
                .ToListAsync();
            foreach (var l in consents)
            {
                timeline.Add(new Patient360TimelineItemDto
                {
                    Timestamp = l.AcceptedAt,
                    Category = "LGPD",
                    Action = "Accepted",
                    Title = $"Termo LGPD v{l.TermVersion} Aceito",
                    Details = $"Hash: {l.SignatureHash[..Math.Min(16, l.SignatureHash.Length)]}..."
                });
            }

            var patientIdStr = patientId.ToString();
            var auditLogs = await _context.AuditLogs.IgnoreQueryFilters().AsNoTracking()
                .Where(al => al.TenantId == tenantId &&
                             (al.EntityId == patientIdStr ||
                              (al.Description != null && al.Description.Contains(patient.FullName))))
                .OrderByDescending(al => al.Timestamp)
                .Take(100)
                .ToListAsync();
            foreach (var al in auditLogs)
            {
                timeline.Add(new Patient360TimelineItemDto
                {
                    Timestamp = al.Timestamp,
                    Category = "Audit",
                    Action = al.Action,
                    Title = $"Auditoria: {al.EntityName} ({al.Action})",
                    Details = al.Description ?? string.Empty,
                    PerformedBy = al.UserFullName
                });
            }

            IEnumerable<Patient360TimelineItemDto> filtered = timeline;
            if (!string.IsNullOrWhiteSpace(category) && !category.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                filtered = filtered.Where(t => t.Category.Equals(category, StringComparison.OrdinalIgnoreCase));
            }
            if (!string.IsNullOrWhiteSpace(action))
            {
                filtered = filtered.Where(t => t.Action.Contains(action, StringComparison.OrdinalIgnoreCase));
            }

            return Ok(new Patient360Dto
            {
                PatientId = patient.Id,
                FullName = patient.FullName,
                Phone = patient.Phone,
                Email = patient.Email,
                HasLgpdConsent = consents.Any(),
                TotalAppointments = appointments.Count,
                TotalEvolutions = evolutions.Count,
                TotalPayments = payments.Count,
                TotalContracts = contracts.Count,
                Timeline = filtered.OrderByDescending(t => t.Timestamp).ToList()
            });
        }

        // ==================== ADM-19: PORTABILIDADE LGPD / EXPORTAÇÃO COMPLETA ZIP ====================

        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("export-tenant/{tenantId:guid}")]
        public async Task<IActionResult> ExportTenantLgpdPackage(Guid tenantId)
        {
            var tenant = await _context.Tenants.IgnoreQueryFilters().AsNoTracking().FirstOrDefaultAsync(t => t.Id == tenantId);
            if (tenant == null) return NotFound("Clínica não encontrada.");

            var patients = await _context.Patients.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenantId).ToListAsync();
            var appointments = await _context.Appointments.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenantId).ToListAsync();
            var evolutions = await _context.Evolutions.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenantId).ToListAsync();
            var plans = await _context.Plans.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenantId).ToListAsync();
            var payments = await _context.Payments.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenantId).ToListAsync();
            var contracts = await _context.PatientContracts.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenantId).ToListAsync();
            var consents = await _context.LgpdConsents.IgnoreQueryFilters().AsNoTracking().Where(x => x.TenantId == tenantId).ToListAsync();

            var jsonOpts = new JsonSerializerOptions { WriteIndented = true };
            using var ms = new MemoryStream();
            using (var zip = new ZipArchive(ms, ZipArchiveMode.Create, leaveOpen: true))
            {
                AddJsonEntry(zip, "clinic.json", new { tenant.Id, tenant.Name, tenant.Document, tenant.Email, tenant.Phone, tenant.CreatedAt }, jsonOpts);
                AddJsonEntry(zip, "patients.json", patients, jsonOpts);
                AddJsonEntry(zip, "appointments.json", appointments, jsonOpts);
                AddJsonEntry(zip, "evolutions.json", evolutions, jsonOpts);
                AddJsonEntry(zip, "plans.json", plans, jsonOpts);
                AddJsonEntry(zip, "payments.json", payments, jsonOpts);
                AddJsonEntry(zip, "contracts.json", contracts.Select(c => new { c.Id, c.PatientId, c.Title, c.SignerName, c.DocumentHashSha256, c.SignedAt }), jsonOpts);
                AddJsonEntry(zip, "lgpd_consents.json", consents, jsonOpts);
            }

            await _auditLogService.LogSecurityActionAsync("TenantLgpdExport", tenantId.ToString(),
                $"Pacote completo LGPD exportado para clínica '{tenant.Name}'.");

            ms.Position = 0;
            var safeName = System.Text.RegularExpressions.Regex.Replace(tenant.Name, @"[^a-zA-Z0-9_-]", "_");
            return File(ms.ToArray(), "application/zip", $"LGPD_Export_{safeName}_{DateTime.UtcNow:yyyyMMdd}.zip");
        }

        private static void AddJsonEntry(ZipArchive zip, string entryName, object data, JsonSerializerOptions options)
        {
            var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
            using var stream = entry.Open();
            using var writer = new StreamWriter(stream, Encoding.UTF8);
            writer.Write(JsonSerializer.Serialize(data, options));
        }

        private static string ComputeSha256(string input)
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(input));
            return Convert.ToHexString(bytes).ToLowerInvariant();
        }
    }
}
