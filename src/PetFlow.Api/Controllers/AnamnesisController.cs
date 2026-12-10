using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Application.Interfaces;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;
using PetFlow.Shared.DTOs.Anamnesis;

namespace PetFlow.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class AnamnesisController : ControllerBase
    {
        private readonly PetFlowDbContext _context;
        private readonly ICurrentUserService _currentUserService;

        private readonly IAuditLogService _auditLogService;

        public AnamnesisController(PetFlowDbContext context, ICurrentUserService currentUserService, IAuditLogService auditLogService)
        {
            _context = context;
            _currentUserService = currentUserService;
            _auditLogService = auditLogService;
        }

        // --- MANAGEMENT (Admin/Professional) ---

        [HttpGet("questions")]
        public async Task<ActionResult<IEnumerable<AnamnesisQuestionDto>>> GetQuestions()
        {
            var questions = await _context.AnamnesisQuestions
                .OrderBy(q => q.DisplayOrder)
                .Select(q => new AnamnesisQuestionDto
                {
                    Id = q.Id,
                    Text = q.Text,
                    Type = q.Type,
                    IsRequired = q.IsRequired,
                    DisplayOrder = q.DisplayOrder
                }).ToListAsync();

            return Ok(questions);
        }

        [HttpPost("questions")]
        public async Task<IActionResult> SaveQuestions([FromBody] List<AnamnesisQuestionDto> dtos)
        {
            var tenantId = _currentUserService.TenantId;
            var existingIds = dtos.Where(d => d.Id != Guid.Empty).Select(d => d.Id).ToList();

            // Mark for deletion anything not in the list
            var toDelete = await _context.AnamnesisQuestions
                .Where(q => !existingIds.Contains(q.Id))
                .ToListAsync();
            
            foreach (var q in toDelete) q.IsDeleted = true;

            foreach (var dto in dtos)
            {
                if (dto.Id == Guid.Empty)
                {
                    _context.AnamnesisQuestions.Add(new AnamnesisQuestion
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        Text = dto.Text,
                        Type = dto.Type,
                        IsRequired = dto.IsRequired,
                        DisplayOrder = dto.DisplayOrder
                    });
                }
                else
                {
                    var q = await _context.AnamnesisQuestions.FindAsync(dto.Id);
                    if (q != null)
                    {
                        q.Text = dto.Text;
                        q.Type = dto.Type;
                        q.IsRequired = dto.IsRequired;
                        q.DisplayOrder = dto.DisplayOrder;
                    }
                }
            }

            await _context.SaveChangesAsync();
            await _auditLogService.LogActionAsync("Update", "AnamnesisQuestions", null, "Configuração de perguntas da anamnese atualizada.");
            return NoContent();
        }

        [HttpGet("responses/{patientId}")]
        public async Task<ActionResult<IEnumerable<AnamnesisResponseDto>>> GetPatientResponses(Guid patientId)
        {
            var questions = await _context.AnamnesisQuestions
                .OrderBy(q => q.DisplayOrder)
                .ToListAsync();

            var responses = await _context.AnamnesisResponses
                .Where(r => r.PatientId == patientId)
                .OrderByDescending(r => r.CreatedAt)
                .ToListAsync();

            var result = questions.Select(q =>
            {
                var resp = responses.FirstOrDefault(r => r.QuestionId == q.Id);
                return new AnamnesisResponseDto
                {
                    QuestionId = q.Id,
                    QuestionText = q.Text,
                    QuestionType = q.Type,
                    IsRequired = q.IsRequired,
                    Answer = resp?.Answer ?? ""
                };
            }).ToList();

            return Ok(result);
        }

        [HttpPost("responses/{patientId}")]
        public async Task<IActionResult> SavePatientResponses(Guid patientId, [FromBody] List<AnamnesisResponseDto> dtos)
        {
            var tenantId = _currentUserService.TenantId;

            // Delete existing responses for these questions to avoid duplicates
            var questionIds = dtos.Select(d => d.QuestionId).ToList();
            var existingResponses = await _context.AnamnesisResponses
                .Where(r => r.PatientId == patientId && questionIds.Contains(r.QuestionId))
                .ToListAsync();
            
            _context.AnamnesisResponses.RemoveRange(existingResponses);

            foreach (var dto in dtos)
            {
                if (!string.IsNullOrWhiteSpace(dto.Answer))
                {
                    _context.AnamnesisResponses.Add(new AnamnesisResponse
                    {
                        Id = Guid.NewGuid(),
                        TenantId = tenantId,
                        PatientId = patientId,
                        QuestionId = dto.QuestionId,
                        Answer = dto.Answer,
                        CreatedAt = DateTime.UtcNow
                    });
                }
            }

            await _context.SaveChangesAsync();
            await _auditLogService.LogActionAsync("Update", "AnamnesisResponses", patientId.ToString(), $"Respostas da anamnese do paciente {patientId} atualizadas.");
            return Ok();
        }

        [HttpPost("generate-token/{patientId}")]
        public async Task<ActionResult<string>> GenerateToken(Guid patientId)
        {
            // Clean old tokens for this patient
            var oldTokens = await _context.AnamnesisTokens
                .Where(t => t.PatientId == patientId)
                .ToListAsync();
            _context.AnamnesisTokens.RemoveRange(oldTokens);

            var token = Guid.NewGuid().ToString("N");
            var anamnesisToken = new AnamnesisToken
            {
                Id = Guid.NewGuid(),
                TenantId = _currentUserService.TenantId,
                PatientId = patientId,
                Token = token,
                ExpiresAt = DateTime.UtcNow.AddDays(7),
                IsUsed = false
            };

            _context.AnamnesisTokens.Add(anamnesisToken);
            await _context.SaveChangesAsync();

            return Ok(token);
        }

        // --- PUBLIC ACCESS (No Authorize) ---

        [AllowAnonymous]
        [HttpGet("public/form/{token}")]
        public async Task<ActionResult<PublicFormDto>> GetPublicForm(string token)
        {
            var tokenEntity = await _context.AnamnesisTokens
                .IgnoreQueryFilters()
                .Include(t => t.Patient)
                .Include(t => t.Tenant)
                .FirstOrDefaultAsync(t => t.Token == token && !t.IsUsed && t.ExpiresAt > DateTime.UtcNow);

            if (tokenEntity == null) return NotFound("Token inválido ou expirado.");

            var questions = await _context.AnamnesisQuestions
                .IgnoreQueryFilters()
                .Where(q => q.TenantId == tokenEntity.TenantId && !q.IsDeleted)
                .OrderBy(q => q.DisplayOrder)
                .Select(q => new AnamnesisQuestionDto
                {
                    Id = q.Id,
                    Text = q.Text,
                    Type = q.Type,
                    IsRequired = q.IsRequired,
                    DisplayOrder = q.DisplayOrder
                }).ToListAsync();

            var form = new PublicFormDto
            {
                ClinicName = tokenEntity.Tenant.Name,
                LogoUrl = tokenEntity.Tenant.LogoUrl,
                PatientName = tokenEntity.Patient.FullName,
                Questions = questions
            };

            return Ok(form);
        }

        [AllowAnonymous]
        [HttpPost("public/submit")]
        public async Task<IActionResult> SubmitPublicForm([FromBody] SubmitAnamnesisDto dto)
        {
            var tokenEntity = await _context.AnamnesisTokens
                .IgnoreQueryFilters()
                .Include(t => t.Patient)
                .FirstOrDefaultAsync(t => t.Token == dto.Token && !t.IsUsed && t.ExpiresAt > DateTime.UtcNow);

            if (tokenEntity == null) return NotFound("Token inválido ou expirado.");

            var questionIds = dto.Responses.Select(r => r.QuestionId).Distinct().ToList();
            var questionsById = await _context.AnamnesisQuestions
                .IgnoreQueryFilters()
                .Where(q => questionIds.Contains(q.Id))
                .ToDictionaryAsync(q => q.Id, q => q.Text ?? string.Empty);

            foreach (var resp in dto.Responses)
            {
                _context.AnamnesisResponses.Add(new AnamnesisResponse
                {
                    Id = Guid.NewGuid(),
                    TenantId = tokenEntity.TenantId,
                    PatientId = tokenEntity.PatientId,
                    QuestionId = resp.QuestionId,
                    Answer = resp.Answer
                });

                // CAD-03: Preenchimento automático de dados cadastrais vazios do paciente via Anamnese
                if (tokenEntity.Patient != null && !string.IsNullOrWhiteSpace(resp.Answer) &&
                    questionsById.TryGetValue(resp.QuestionId, out var qText))
                {
                    ApplyAnamnesisAnswerToPatient(tokenEntity.Patient, qText, resp.Answer.Trim());
                }
            }

            tokenEntity.IsUsed = true;
            await _context.SaveChangesAsync();
            await _auditLogService.LogActionAsync("Submit", "AnamnesisPublic", tokenEntity.PatientId.ToString(), "Formulário público de anamnese enviado pelo paciente.");

            return Ok();
        }

        private static void ApplyAnamnesisAnswerToPatient(Patient patient, string questionText, string answer)
        {
            var q = questionText.ToLowerInvariant();
            if (string.IsNullOrWhiteSpace(patient.CPF) && q.Contains("cpf"))
            {
                var digits = System.Text.RegularExpressions.Regex.Replace(answer, @"\D", "");
                if (digits.Length == 11) patient.CPF = digits;
            }
            else if (string.IsNullOrWhiteSpace(patient.Email) && (q.Contains("e-mail") || q.Contains("email")))
            {
                if (answer.Contains('@') && answer.Length <= 100) patient.Email = answer.ToLowerInvariant();
            }
            else if (string.IsNullOrWhiteSpace(patient.Phone) && (q.Contains("telefone") || q.Contains("celular") || q.Contains("whatsapp")))
            {
                var digits = System.Text.RegularExpressions.Regex.Replace(answer, @"\D", "");
                if (digits.Length >= 10 && digits.Length <= 20) patient.Phone = digits;
            }
            else if (!patient.BirthDate.HasValue && (q.Contains("nascimento") || q.Contains("data de nasc")))
            {
                if (DateTime.TryParse(answer, new System.Globalization.CultureInfo("pt-BR"), System.Globalization.DateTimeStyles.None, out var birthDate) ||
                    DateTime.TryParse(answer, out birthDate))
                {
                    if (birthDate.Year > 1900 && birthDate <= DateTime.Today)
                        patient.BirthDate = birthDate;
                }
            }
            else if (string.IsNullOrWhiteSpace(patient.Address) && (q.Contains("endereço") || q.Contains("endereco")))
            {
                patient.Address = answer.Length > 200 ? answer[..200] : answer;
            }
            else if (string.IsNullOrWhiteSpace(patient.City) && q.Contains("cidade"))
            {
                patient.City = answer.Length > 100 ? answer[..100] : answer;
            }
            else if (string.IsNullOrWhiteSpace(patient.ZipCode) && q.Contains("cep"))
            {
                var digits = System.Text.RegularExpressions.Regex.Replace(answer, @"\D", "");
                if (digits.Length == 8) patient.ZipCode = digits;
            }
            else if (string.IsNullOrWhiteSpace(patient.RG) && (q.Contains("rg") || q.Contains("identidade")))
            {
                patient.RG = answer.Length > 20 ? answer[..20] : answer;
            }
            else if (string.IsNullOrWhiteSpace(patient.Neighborhood) && q.Contains("bairro"))
            {
                patient.Neighborhood = answer.Length > 100 ? answer[..100] : answer;
            }
        }
    }
}
