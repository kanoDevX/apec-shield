using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Integrity;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Results;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai;

/// <summary>Integrity reports of the teacher's own tests (row-level security enforces the same rule in SQL Server).</summary>
internal sealed class IntegrityReportService(ApecShieldDbContext db, OwnedContent owned, IAuditLogger audit) : IIntegrityReportService
{
    private const int MaxReports = 1000;

    public async Task<Result<IReadOnlyList<IntegrityReportDetailDto>>> ListAsync(Guid testId, CancellationToken cancellationToken)
    {
        if (!await owned.Tests().AnyAsync(t => t.Id == testId, cancellationToken))
        {
            return ResultsErrors.TestNotFound;
        }

        var reports = await db.IntegrityReports.AsNoTracking().Where(r => r.TestId == testId)
            .OrderByDescending(r => r.GeneratedAt).Take(MaxReports).ToListAsync(cancellationToken);
        return reports.Select(ToDetail).ToList();
    }

    public async Task<Result<IntegrityReportDetailDto>> GetAsync(Guid reportId, CancellationToken cancellationToken)
    {
        var tests = owned.Tests();
        var report = await db.IntegrityReports.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == reportId && tests.Any(t => t.Id == r.TestId), cancellationToken);
        if (report is null)
        {
            return Error.NotFound(AiErrors.ReportNotFound);
        }

        await audit.WriteAsync(AuditActions.IncidentReportViewed, nameof(IntegrityReport), report.Id.ToString(),
            new { report.TestId, report.AttemptId }, cancellationToken: cancellationToken);
        return ToDetail(report);
    }

    private static IntegrityReportDetailDto ToDetail(IntegrityReport report) =>
        new(report.TestId, report.AttemptId, report.Kind, report.SourceJobId, AttemptReviewReader.ToDto(report));
}
