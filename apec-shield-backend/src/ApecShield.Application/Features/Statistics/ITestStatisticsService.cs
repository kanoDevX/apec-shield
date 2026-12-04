using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Statistics;

/// <summary>
/// Statistics of the caller's own tests and modules (404 otherwise). Practice attempts (F10) are left out unless
/// <c>includePractice</c> is set; the module view (the gradebook) leaves practice tests out entirely then.
/// </summary>
public interface ITestStatisticsService
{
    Task<Result<TestStatisticsDto>> GetTestAsync(Guid testId, bool includePractice, CancellationToken cancellationToken);

    Task<Result<ModuleStatisticsDto>> GetModuleAsync(Guid moduleId, bool includePractice, CancellationToken cancellationToken);
}
