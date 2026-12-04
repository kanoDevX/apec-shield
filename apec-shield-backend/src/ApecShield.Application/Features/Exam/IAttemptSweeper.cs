namespace ApecShield.Application.Features.Exam;

/// <summary>Background enforcement of deadlines and heartbeats. Idempotent and safe with several app instances.</summary>
public interface IAttemptSweeper
{
    /// <summary>Auto-submits attempts whose deadline (plus grace) has passed. Returns how many were closed.</summary>
    Task<int> EnforceDeadlinesAsync(CancellationToken cancellationToken);

    /// <summary>Ends attempts without a heartbeat for longer than the test's timeout. Returns how many were closed.</summary>
    Task<int> DetectLostConnectionsAsync(CancellationToken cancellationToken);
}
