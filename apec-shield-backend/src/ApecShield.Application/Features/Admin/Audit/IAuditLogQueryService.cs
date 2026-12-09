using ApecShield.Application.Common.Paging;
using ApecShield.Application.Features.Files;

namespace ApecShield.Application.Features.Admin.Audit;

/// <summary>Read-only access to the audit log.</summary>
public interface IAuditLogQueryService
{
    Task<PagedResult<AuditLogEntryDto>> ListAsync(AuditLogQuery query, CancellationToken cancellationToken);

    /// <summary>The filtered log as CSV (newest first, at most <see cref="MaxExportRows"/> rows).</summary>
    Task<FileDownload> ExportCsvAsync(AuditLogQuery query, CancellationToken cancellationToken);

    const int MaxExportRows = 50_000;
}
