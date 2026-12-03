using ApecShield.Application.Common.Paging;

namespace ApecShield.Application.Features.Admin.Audit;

/// <summary>Read-only access to the audit log.</summary>
public interface IAuditLogQueryService
{
    Task<PagedResult<AuditLogEntryDto>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken);
}
