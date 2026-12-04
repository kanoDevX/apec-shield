using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Statistics;

/// <summary>Statistics of the caller's own tests and modules (404 otherwise).</summary>
public interface ITestStatisticsService
{
    Task<Result<TestStatisticsDto>> GetTestAsync(Guid testId, CancellationToken cancellationToken);

    Task<Result<ModuleStatisticsDto>> GetModuleAsync(Guid moduleId, CancellationToken cancellationToken);
}
