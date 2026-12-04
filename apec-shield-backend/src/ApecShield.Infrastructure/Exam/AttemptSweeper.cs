using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Finds candidates with one cheap query and processes each in its own system-scoped unit of work
/// (<see cref="AttemptSweepWorker"/>), so one failing attempt never blocks the others.
/// </summary>
internal sealed partial class AttemptSweeper(IServiceScopeFactory scopes, ILogger<AttemptSweeper> logger)
    : IAttemptSweeper
{
    private const int BatchSize = 200;

    /// <summary>Smallest allowed heartbeat timeout: attempts with a fresher heartbeat cannot be stale.</summary>
    private static readonly TimeSpan MinHeartbeatTimeout = TimeSpan.FromSeconds(10);

    public Task<int> EnforceDeadlinesAsync(CancellationToken cancellationToken) =>
        SweepAsync(
            (db, clock) =>
            {
                var cutoff = clock.Now - clock.Grace;
                return db.Attempts.Where(a => a.Status == AttemptStatus.InProgress && a.DeadlineAt < cutoff)
                    .OrderBy(a => a.DeadlineAt);
            },
            (worker, id, ct) => worker.AutoSubmitIfExpiredAsync(id, ct),
            cancellationToken);

    public Task<int> DetectLostConnectionsAsync(CancellationToken cancellationToken) =>
        SweepAsync(
            (db, clock) =>
            {
                var staleBefore = clock.Now - MinHeartbeatTimeout;
                var startedBefore = clock.Now - TimeSpan.FromSeconds(clock.Options.ConnectionSetupGraceSeconds);
                return db.Attempts.Where(a => a.Status == AttemptStatus.InProgress && a.StartedAt < startedBefore
                        && !a.IsPractice && !a.AwaitingEntry
                        && (a.LastHeartbeatAt == null || a.LastHeartbeatAt < staleBefore))
                    .OrderBy(a => a.LastHeartbeatAt);
            },
            (worker, id, ct) => worker.TerminateIfHeartbeatLostAsync(id, ct),
            cancellationToken);

    private async Task<int> SweepAsync(
        Func<ApecShieldDbContext, ExamClock, IQueryable<Attempt>> candidates,
        Func<AttemptSweepWorker, Guid, CancellationToken, Task<bool>> process,
        CancellationToken cancellationToken)
    {
        List<Guid> ids;
        await using (var scope = SystemScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
            var clock = scope.ServiceProvider.GetRequiredService<ExamClock>();
            ids = await candidates(db, clock).Select(a => a.Id).Take(BatchSize).ToListAsync(cancellationToken);
        }

        var closed = 0;
        foreach (var id in ids)
        {
            try
            {
                await using var scope = SystemScope();
                if (await process(scope.ServiceProvider.GetRequiredService<AttemptSweepWorker>(), id, cancellationToken))
                {
                    closed++;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogSweepFailed(logger, ex, id);
            }
        }

        return closed;
    }

    private AsyncServiceScope SystemScope()
    {
        var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        return scope;
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Background processing of attempt {AttemptId} failed")]
    private static partial void LogSweepFailed(ILogger logger, Exception exception, Guid attemptId);
}
