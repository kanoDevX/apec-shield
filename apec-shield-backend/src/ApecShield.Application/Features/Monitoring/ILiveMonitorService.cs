using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Monitoring;

/// <summary>Live view of a test for its owner.</summary>
public interface ILiveMonitorService
{
    /// <summary>Snapshot of all active and recently ended attempts (404 unless the caller owns the test).</summary>
    Task<Result<LiveTestDto>> GetAsync(Guid testId, CancellationToken cancellationToken);

    /// <summary>
    /// Hub subscription check: the teacher owns the test's module or is its Editor (F15). Runs with the system identity;
    /// the teacher id is explicit.
    /// </summary>
    Task<bool> CanMonitorAsync(Guid teacherId, Guid testId, CancellationToken cancellationToken);

    /// <summary>The single attempt as a live row (for pushes after a change), or <c>null</c>.</summary>
    Task<LiveAttemptDto?> RowAsync(Guid attemptId, CancellationToken cancellationToken);
}
