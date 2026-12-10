using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;
using PetFlow.Shared.DTOs.Common;
using PetFlow.Shared.DTOs.Audit;

namespace PetFlow.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class AuditController : ControllerBase
    {
        private readonly PetFlow.Application.Interfaces.IPetFlowDbContext _context;

        public AuditController(PetFlow.Application.Interfaces.IPetFlowDbContext context)
        {
            _context = context;
        }

        /// <summary>
        /// Busca paginada de logs de auditoria com filtros avançados e suporte a índices MySQL (ADM-05).
        /// </summary>
        [Authorize(Roles = "SuperAdmin,SupportAdmin")]
        [HttpGet("paged")]
        public async Task<ActionResult<PagedResultDto<AuditLog>>> GetPagedAuditLogs([FromQuery] AuditLogFilterDto filter)
        {
            var query = _context.AuditLogs.IgnoreQueryFilters().AsNoTracking().AsQueryable();

            if (filter.TenantId.HasValue && filter.TenantId.Value != Guid.Empty)
            {
                query = query.Where(l => l.TenantId == filter.TenantId.Value);
            }

            if (!string.IsNullOrWhiteSpace(filter.Action))
            {
                query = query.Where(l => l.Action == filter.Action);
            }

            if (!string.IsNullOrWhiteSpace(filter.EntityName))
            {
                query = query.Where(l => l.EntityName == filter.EntityName);
            }

            if (!string.IsNullOrWhiteSpace(filter.EntityId))
            {
                query = query.Where(l => l.EntityId == filter.EntityId);
            }

            if (!string.IsNullOrWhiteSpace(filter.UserId))
            {
                query = query.Where(l => l.UserId == filter.UserId);
            }

            if (filter.StartDate.HasValue)
            {
                query = query.Where(l => l.Timestamp >= filter.StartDate.Value);
            }

            if (filter.EndDate.HasValue)
            {
                // Inclui até o fim do dia caso venha apenas data sem hora
                var end = filter.EndDate.Value;
                if (end.TimeOfDay == TimeSpan.Zero)
                    end = end.AddDays(1).AddTicks(-1);

                query = query.Where(l => l.Timestamp <= end);
            }

            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var term = filter.Search.Trim();
                query = query.Where(l =>
                    (l.UserFullName != null && EF.Functions.Like(l.UserFullName, $"%{term}%")) ||
                    (l.Description != null && EF.Functions.Like(l.Description, $"%{term}%")) ||
                    (l.EntityId != null && EF.Functions.Like(l.EntityId, $"%{term}%")));
            }

            var totalCount = await query.CountAsync();

            int pageNumber = filter.PageNumber < 1 ? 1 : filter.PageNumber;
            int pageSize = filter.PageSize < 1 ? 20 : (filter.PageSize > 100 ? 100 : filter.PageSize);

            var items = await query
                .OrderByDescending(l => l.Timestamp)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return Ok(new PagedResultDto<AuditLog>(items, totalCount, pageNumber, pageSize));
        }

        /// <summary>
        /// Central de Erros e Exceções em Tempo Real (ADM-08): Busca paginada de exceções.
        /// </summary>
        [Authorize(Roles = "SuperAdmin,SupportAdmin")]
        [HttpGet("errors")]
        public async Task<ActionResult<PagedResultDto<SystemExceptionDto>>> GetSystemExceptions([FromQuery] SystemExceptionFilterDto filter)
        {
            var query = _context.SystemExceptionLogs.IgnoreQueryFilters().AsNoTracking().AsQueryable();

            if (filter.TenantId.HasValue && filter.TenantId.Value != Guid.Empty)
            {
                query = query.Where(e => e.TenantId == filter.TenantId.Value);
            }

            if (filter.IsResolved.HasValue)
            {
                query = query.Where(e => e.IsResolved == filter.IsResolved.Value);
            }

            if (filter.StartDate.HasValue)
            {
                query = query.Where(e => e.Timestamp >= filter.StartDate.Value);
            }

            if (filter.EndDate.HasValue)
            {
                var end = filter.EndDate.Value;
                if (end.TimeOfDay == TimeSpan.Zero)
                    end = end.AddDays(1).AddTicks(-1);

                query = query.Where(e => e.Timestamp <= end);
            }

            if (!string.IsNullOrWhiteSpace(filter.Search))
            {
                var term = filter.Search.Trim();
                query = query.Where(e =>
                    EF.Functions.Like(e.Message, $"%{term}%") ||
                    EF.Functions.Like(e.Path, $"%{term}%") ||
                    (e.TenantName != null && EF.Functions.Like(e.TenantName, $"%{term}%")) ||
                    (e.UserEmail != null && EF.Functions.Like(e.UserEmail, $"%{term}%")));
            }

            var totalCount = await query.CountAsync();

            int pageNumber = filter.PageNumber < 1 ? 1 : filter.PageNumber;
            int pageSize = filter.PageSize < 1 ? 20 : (filter.PageSize > 100 ? 100 : filter.PageSize);

            var items = await query
                .OrderByDescending(e => e.Timestamp)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .Select(e => new SystemExceptionDto
                {
                    Id = e.Id,
                    TenantId = e.TenantId,
                    TenantName = e.TenantName,
                    UserId = e.UserId,
                    UserEmail = e.UserEmail,
                    Path = e.Path,
                    Method = e.Method,
                    QueryString = e.QueryString,
                    StatusCode = e.StatusCode,
                    ExceptionType = e.ExceptionType,
                    Message = e.Message,
                    StackTrace = e.StackTrace,
                    ClientIp = e.ClientIp,
                    UserAgent = e.UserAgent,
                    Timestamp = e.Timestamp,
                    IsResolved = e.IsResolved,
                    ResolvedAt = e.ResolvedAt,
                    ResolvedBy = e.ResolvedBy,
                    Notes = e.Notes
                })
                .ToListAsync();

            return Ok(new PagedResultDto<SystemExceptionDto>(items, totalCount, pageNumber, pageSize));
        }

        /// <summary>
        /// Resumo dos erros nas últimas 24 horas e pendências (ADM-08).
        /// </summary>
        [Authorize(Roles = "SuperAdmin,SupportAdmin")]
        [HttpGet("errors/summary")]
        public async Task<ActionResult<SystemExceptionSummaryDto>> GetSystemExceptionsSummary()
        {
            var since24h = DateTime.UtcNow.AddHours(-24);
            var query = _context.SystemExceptionLogs.IgnoreQueryFilters();

            var last24hCount = await query.Where(e => e.Timestamp >= since24h).CountAsync();
            var unresolvedCount = await query.Where(e => !e.IsResolved).CountAsync();
            var totalCount = await query.CountAsync();

            return Ok(new SystemExceptionSummaryDto
            {
                Last24HoursCount = last24hCount,
                UnresolvedCount = unresolvedCount,
                TotalCount = totalCount
            });
        }

        /// <summary>
        /// Marca um erro como resolvido pelo SuperAdmin (ADM-08).
        /// </summary>
        [Authorize(Roles = "SuperAdmin,SupportAdmin")]
        [HttpPost("errors/{id}/resolve")]
        public async Task<IActionResult> ResolveSystemException(Guid id, [FromBody] ResolveExceptionRequest? request)
        {
            var exceptionLog = await _context.SystemExceptionLogs
                .IgnoreQueryFilters()
                .FirstOrDefaultAsync(e => e.Id == id);

            if (exceptionLog == null)
            {
                return NotFound(new { message = "Registro de exceção não encontrado." });
            }

            var currentUserName = User.FindFirst(ClaimTypes.Name)?.Value 
                               ?? User.FindFirst("unique_name")?.Value 
                               ?? "SuperAdmin";

            exceptionLog.IsResolved = true;
            exceptionLog.ResolvedAt = DateTime.UtcNow;
            exceptionLog.ResolvedBy = currentUserName;
            if (!string.IsNullOrWhiteSpace(request?.Notes))
            {
                exceptionLog.Notes = request.Notes;
            }

            await _context.SaveChangesAsync();
            return Ok(new { message = "Exceção marcada como resolvida com sucesso." });
        }

        /// <summary>
        /// Limpeza manual de logs de exceção resolvidas.
        /// </summary>
        [Authorize(Roles = "SuperAdmin,SupportAdmin")]
        [HttpDelete("errors/cleanup")]
        public async Task<IActionResult> CleanupExceptions([FromQuery] int days = 30)
        {
            var cutoffDate = DateTime.UtcNow.AddDays(-days);
            var count = await _context.SystemExceptionLogs
                .IgnoreQueryFilters()
                .Where(e => e.IsResolved && e.Timestamp < cutoffDate)
                .ExecuteDeleteAsync();

            return Ok(new { Count = count, CutoffDate = cutoffDate });
        }

        [Authorize(Roles = "SuperAdmin,SupportAdmin")]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<AuditLog>>> GetAuditLogs(
            [FromQuery] int count = 100,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            var query = _context.AuditLogs.IgnoreQueryFilters().AsQueryable();

            if (startDate.HasValue)
                query = query.Where(l => l.Timestamp >= startDate.Value);
            
            if (endDate.HasValue)
                query = query.Where(l => l.Timestamp <= endDate.Value);

            var logs = await query
                .OrderByDescending(l => l.Timestamp)
                .Take(count)
                .ToListAsync();

            return Ok(logs);
        }

        [Authorize(Roles = "SuperAdmin,SupportAdmin")]
        [HttpGet("tenant/{tenantId}")]
        public async Task<ActionResult<IEnumerable<AuditLog>>> GetTenantAuditLogs(
            Guid tenantId, 
            [FromQuery] int count = 100,
            [FromQuery] DateTime? startDate = null,
            [FromQuery] DateTime? endDate = null)
        {
            var query = _context.AuditLogs.IgnoreQueryFilters().Where(l => l.TenantId == tenantId).AsQueryable();

            if (startDate.HasValue)
                query = query.Where(l => l.Timestamp >= startDate.Value);
            
            if (endDate.HasValue)
                query = query.Where(l => l.Timestamp <= endDate.Value);

            var logs = await query
                .OrderByDescending(l => l.Timestamp)
                .Take(count)
                .ToListAsync();

            return Ok(logs);
        }

        [Authorize(Roles = "SuperAdmin,SupportAdmin")]
        [HttpDelete("cleanup")]
        public async Task<IActionResult> CleanupLogs([FromQuery] int days = 30)
        {
            var cutoffDate = DateTime.UtcNow.AddDays(-days);
            var count = await _context.AuditLogs
                .IgnoreQueryFilters()
                .Where(l => l.Timestamp < cutoffDate)
                .ExecuteDeleteAsync();

            return Ok(new { Count = count, CutoffDate = cutoffDate });
        }

        [HttpPost("log")]
        public async Task<IActionResult> LogAudit([FromBody] AuditLogRequest request)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var tenantIdClaim = User.FindFirst("tenant_id")?.Value;
            var tenantId = Guid.TryParse(tenantIdClaim, out var tid) ? tid : Guid.Empty;
            var fullName = User.FindFirst(ClaimTypes.Name)?.Value ?? User.FindFirst("unique_name")?.Value;

            var log = new AuditLog
            {
                TenantId = tenantId,
                UserId = userId,
                UserFullName = fullName,
                Action = request.Action,
                EntityName = request.EntityName,
                EntityId = request.EntityId,
                Description = request.Description,
                Timestamp = DateTime.UtcNow
            };

            _context.AuditLogs.Add(log);
            await _context.SaveChangesAsync();
            return Ok();
        }
    }

    public class AuditLogRequest
    {
        public string Action { get; set; } = null!;
        public string EntityName { get; set; } = null!;
        public string? EntityId { get; set; }
        public string? Description { get; set; }
    }

    public class ResolveExceptionRequest
    {
        public string? Notes { get; set; }
    }
}
