using System.Text.Json;
using ApecShield.Application.Common;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Common;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai.Assist;

/// <summary>Quality reports of the tests whose results the teacher may see (ViewResults); others behave like missing ones.</summary>
internal sealed class QualityReportService(ApecShieldDbContext db, OwnedContent owned) : IQualityReportService
{
    public async Task<Result<IReadOnlyList<QualityReportDto>>> ListAsync(Guid testId, CancellationToken cancellationToken)
    {
        if (!await owned.Tests(ModulePermission.ViewResults).AnyAsync(t => t.Id == testId, cancellationToken))
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        var reports = await db.QualityReports.AsNoTracking().Where(r => r.TestId == testId).OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
        return reports.ConvertAll(ToDto);
    }

    public async Task<Result<QualityReportDto>> GetAsync(Guid reportId, CancellationToken cancellationToken)
    {
        var tests = owned.Tests(ModulePermission.ViewResults);
        var report = await db.QualityReports.AsNoTracking()
            .SingleOrDefaultAsync(r => r.Id == reportId && tests.Any(t => t.Id == r.TestId), cancellationToken);
        return report is null ? Error.NotFound(AiErrors.QualityReportNotFound) : ToDto(report);
    }

    private static QualityReportDto ToDto(QualityReport report) =>
        new(report.Id, report.TestId, report.CreatedAt, report.Summary, LanguageCodes.FromContentLanguage(report.Language),
            report.ModelUsed, JsonSerializer.Deserialize<List<QualityIssueDto>>(report.IssuesJson, DomainJson.Options) ?? []);
}
