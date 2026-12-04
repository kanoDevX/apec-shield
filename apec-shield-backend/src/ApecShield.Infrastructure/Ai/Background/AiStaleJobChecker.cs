using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Ai;
using ApecShield.Infrastructure.Ai.Results;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai.Background;

/// <summary>
/// Polling fallback for lost callbacks (spec §12.2): a job dispatched more than <c>PollAfterMinutes</c> ago is asked
/// for with <c>GET /v1/jobs/{id}</c>; a final answer is applied like a callback. After <c>JobTimeoutMinutes</c> the job
/// fails with <c>AI_JOB_TIMEOUT</c>.
/// </summary>
internal sealed class AiStaleJobChecker(
    ApecShieldDbContext db,
    IAiServiceClient client,
    AiResultApplier applier,
    AiJobEvents events,
    IOptions<AiServiceOptions> options,
    TimeProvider time)
{
    private const int BatchSize = 20;

    public async Task<int> CheckAsync(CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        var pollBefore = now.AddMinutes(-options.Value.PollAfterMinutes);
        var timeoutBefore = now.AddMinutes(-options.Value.JobTimeoutMinutes);
        var ids = await db.AiJobs.Where(j => j.Status == AiJobStatus.Processing && j.DispatchedAt <= pollBefore)
            .OrderBy(j => j.DispatchedAt).Select(j => j.Id).Take(BatchSize).ToListAsync(cancellationToken);

        var finished = 0;
        foreach (var id in ids)
        {
            db.ChangeTracker.Clear();
            var job = await db.AiJobs.SingleAsync(j => j.Id == id, cancellationToken);
            var remote = await client.GetJobAsync(job.Id, cancellationToken);
            if (remote is not null && (remote.Type is null || string.Equals(remote.Type, job.Type.ToString(), StringComparison.Ordinal))
                && (string.Equals(remote.Status, AiResultApplier.CompletedStatus, StringComparison.Ordinal)
                    || string.Equals(remote.Status, AiResultApplier.FailedStatus, StringComparison.Ordinal)))
            {
                finished += (await applier.ApplyAsync(job, remote, cancellationToken)).Changed ? 1 : 0;
            }
            else if (job.DispatchedAt <= timeoutBefore)
            {
                job.Fail(AiErrors.JobTimedOut, now);
                events.Finished(job);
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                    await events.NotifyAsync(job, cancellationToken);
                    finished++;
                }
                catch (DbUpdateConcurrencyException)
                {
                    // The callback arrived meanwhile.
                }
            }
        }

        return finished;
    }
}
