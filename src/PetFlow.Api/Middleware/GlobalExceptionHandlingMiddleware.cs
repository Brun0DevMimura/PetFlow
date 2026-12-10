using System;
using System.Security.Claims;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using PetFlow.Domain.Entities;
using PetFlow.Infrastructure.Data;

namespace PetFlow.Api.Middleware
{
    public class GlobalExceptionHandlingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly ILogger<GlobalExceptionHandlingMiddleware> _logger;

        public GlobalExceptionHandlingMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandlingMiddleware> logger)
        {
            _next = next;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Exceção não tratada capturada pelo GlobalExceptionHandlingMiddleware: {Message}", ex.Message);
                await HandleExceptionAsync(context, ex);
            }
        }

        private async Task HandleExceptionAsync(HttpContext context, Exception ex)
        {
            if (context.Response.HasStarted)
            {
                _logger.LogWarning("A resposta HTTP já havia sido iniciada. Não foi possível registrar o corpo de erro.");
                return;
            }

            var exceptionId = Guid.NewGuid();
            var timestamp = DateTime.UtcNow;

            // Coleta de metadados do contexto
            string? userId = context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            string? userEmail = context.User?.FindFirst(ClaimTypes.Email)?.Value 
                               ?? context.User?.FindFirst("email")?.Value;
            
            var tenantIdClaim = context.User?.FindFirst("tenant_id")?.Value;
            Guid? tenantId = Guid.TryParse(tenantIdClaim, out var tid) ? tid : null;
            string? tenantName = context.User?.FindFirst("tenant_name")?.Value;

            string path = context.Request.Path.Value ?? string.Empty;
            string method = context.Request.Method;
            string? queryString = context.Request.QueryString.HasValue ? context.Request.QueryString.Value : null;
            string? clientIp = context.Connection.RemoteIpAddress?.ToString();
            string? userAgent = context.Request.Headers["User-Agent"].ToString();

            // Persistência assíncrona segura no banco para o Live Error Tracker (ADM-08)
            try
            {
                using var scope = context.RequestServices.CreateScope();
                var dbContext = scope.ServiceProvider.GetRequiredService<PetFlowDbContext>();

                // Se não tínhamos tenantName na claim mas temos tenantId, tenta recuperar rápido
                if (tenantId.HasValue && string.IsNullOrEmpty(tenantName))
                {
                    var tenant = await dbContext.Tenants.FindAsync(tenantId.Value);
                    if (tenant != null)
                    {
                        tenantName = tenant.Name;
                    }
                }

                var exceptionLog = new SystemExceptionLog
                {
                    Id = exceptionId,
                    TenantId = tenantId,
                    TenantName = tenantName,
                    UserId = userId,
                    UserEmail = userEmail,
                    Path = path,
                    Method = method,
                    QueryString = queryString,
                    StatusCode = StatusCodes.Status500InternalServerError,
                    ExceptionType = ex.GetType().FullName ?? ex.GetType().Name,
                    Message = ex.Message,
                    StackTrace = ex.ToString(),
                    ClientIp = clientIp,
                    UserAgent = userAgent,
                    Timestamp = timestamp,
                    IsResolved = false
                };

                dbContext.SystemExceptionLogs.Add(exceptionLog);
                await dbContext.SaveChangesAsync();
            }
            catch (Exception dbEx)
            {
                _logger.LogError(dbEx, "Falha ao gravar exceção na tabela SystemExceptionLogs.");
            }

            // Retorno padronizado em JSON
            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json";

            var responsePayload = new
            {
                statusCode = StatusCodes.Status500InternalServerError,
                error = "Internal Server Error",
                message = "Ocorreu um erro interno no servidor. O incidente foi registrado para o suporte técnico.",
                errorId = exceptionId,
                timestamp = timestamp
            };

            var jsonOptions = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
            await context.Response.WriteAsync(JsonSerializer.Serialize(responsePayload, jsonOptions));
        }
    }
}
