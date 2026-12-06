using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Ai;

public interface IQualityReportService
{
    Task<Result<IReadOnlyList<QualityReportDto>>> ListAsync(Guid testId, CancellationToken cancellationToken);

    Task<Result<QualityReportDto>> GetAsync(Guid reportId, CancellationToken cancellationToken);
}
