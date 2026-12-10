using System;

namespace PetFlow.Shared.DTOs.Audit
{
    public class SystemExceptionDto
    {
        public Guid Id { get; set; }
        public Guid? TenantId { get; set; }
        public string? TenantName { get; set; }
        public string? UserId { get; set; }
        public string? UserEmail { get; set; }
        public string Path { get; set; } = string.Empty;
        public string Method { get; set; } = string.Empty;
        public string? QueryString { get; set; }
        public int StatusCode { get; set; }
        public string ExceptionType { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public string? StackTrace { get; set; }
        public string? ClientIp { get; set; }
        public string? UserAgent { get; set; }
        public DateTime Timestamp { get; set; }
        public bool IsResolved { get; set; }
        public DateTime? ResolvedAt { get; set; }
        public string? ResolvedBy { get; set; }
        public string? Notes { get; set; }
    }

    public class SystemExceptionFilterDto
    {
        public Guid? TenantId { get; set; }
        public bool? IsResolved { get; set; }
        public string? Search { get; set; }
        public DateTime? StartDate { get; set; }
        public DateTime? EndDate { get; set; }
        public int PageNumber { get; set; } = 1;
        public int PageSize { get; set; } = 20;
    }

    public class SystemExceptionSummaryDto
    {
        public int Last24HoursCount { get; set; }
        public int UnresolvedCount { get; set; }
        public int TotalCount { get; set; }
    }
}
