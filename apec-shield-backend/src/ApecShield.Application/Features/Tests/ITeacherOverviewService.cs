using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Tests;

public interface ITeacherOverviewService
{
    /// <summary>Published tests of the caller's modules that are open now or open before <paramref name="until"/> (at most 2 days ahead).</summary>
    Task<IReadOnlyList<TodayTestDto>> TodayAsync(DateTimeOffset? until, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<TestProgressDto>>> ProgressAsync(Guid moduleId, CancellationToken cancellationToken);
}
