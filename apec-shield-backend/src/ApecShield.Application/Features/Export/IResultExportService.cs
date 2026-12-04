using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Files;

namespace ApecShield.Application.Features.Export;

/// <summary>
/// Exports a test's results. <c>xlsx</c>: sheets Results, Questions (item analysis) and Violations;
/// <c>csv</c>: the Results table. Headers are localised (<c>en</c>, <c>ru</c>, <c>kk</c>) and every text
/// cell is neutralised against formula injection.
/// </summary>
public interface IResultExportService
{
    Task<Result<FileDownload>> ExportAsync(Guid testId, ExportFormat format, string language, CancellationToken cancellationToken);
}
