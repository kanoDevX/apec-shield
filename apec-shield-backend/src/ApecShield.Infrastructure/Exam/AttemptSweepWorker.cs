using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Processes one attempt for the background sweeps (in its own system-scoped unit of work). The
/// attempt's row lock plus a re-check of the condition make the work idempotent across instances:
/// whoever comes second finds the attempt no longer in progress and does nothing.
/// </summary>
internal sealed class AttemptSweepWorker(
    ApecShieldDbContext db,
    AttemptFinalizer finalizer,
    IViolationPolicy policy,
    IHeartbeatTracker heartbeats,
    ExamPushes pushes,
    ExamClock clock)
{
    public Task<bool> AutoSubmitIfExpiredAsync(Guid attemptId, CancellationToken cancellationToken) =>
        RunAsync(attemptId, async (attempt, _, now, ct) =>
        {
            if (!clock.IsPastDeadline(attempt, now))
            {
                return false;
            }

            await finalizer.FinishAsync(attempt, AttemptEnding.Timeout, now, violation: null, ct);
            return true;
        }, cancellationToken);

    public Task<bool> TerminateIfHeartbeatLostAsync(Guid attemptId, CancellationToken cancellationToken) =>
        RunAsync(attemptId, async (attempt, test, now, ct) =>
        {
            var setupGrace = TimeSpan.FromSeconds(clock.Options.ConnectionSetupGraceSeconds);
            if (now - attempt.StartedAt < setupGrace)
            {
                return false;
            }

            var live = heartbeats.LastHeartbeat(attempt.Id);
            if (live is { } seen && seen > (attempt.LastHeartbeatAt ?? DateTimeOffset.MinValue))
            {
                attempt.RecordHeartbeat(seen); // fresher in memory than in the database
            }

            if (!attempt.IsHeartbeatStale(now, TimeSpan.FromSeconds(test.AntiCheat.HeartbeatTimeoutSeconds)))
            {
                return false;
            }

            var outcome = await policy.ApplyAsync(attempt, test.AntiCheat, new ViolationReport(ViolationType.HeartbeatLost), ct);
            return outcome.Action == ViolationAction.Terminated;
        }, cancellationToken);

    private async Task<bool> RunAsync(Guid attemptId,
        Func<Attempt, Domain.Tests.Test, DateTimeOffset, CancellationToken, Task<bool>> work, CancellationToken cancellationToken)
    {
        var changed = await ExamTransactions.RunAsync(db, async ct =>
        {
            pushes.Reset();
            await ExamTransactions.LockAttemptAsync(db, attemptId, ct);
            var attempt = await db.Attempts.Include(a => a.Questions).SingleOrDefaultAsync(a => a.Id == attemptId, ct);
            if (attempt is null || attempt.Status != AttemptStatus.InProgress)
            {
                return false;
            }

            var test = await db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).AsNoTracking()
                .SingleAsync(t => t.Id == attempt.TestId, ct);
            var result = await work(attempt, test, clock.Now, ct);
            await db.SaveChangesAsync(ct);
            return result;
        }, cancellationToken);
        await pushes.FlushAsync(cancellationToken);
        return changed;
    }
}
