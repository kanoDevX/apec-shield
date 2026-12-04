using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Ai;

/// <summary>Integrity reports of the calling teacher's tests, newest first.</summary>
public interface IIntegrityReportService
{
    Task<Result<IReadOnlyList<IntegrityReportDetailDto>>> ListAsync(Guid testId, CancellationToken cancellationToken);

    Task<Result<IntegrityReportDetailDto>> GetAsync(Guid reportId, CancellationToken cancellationToken);
}
