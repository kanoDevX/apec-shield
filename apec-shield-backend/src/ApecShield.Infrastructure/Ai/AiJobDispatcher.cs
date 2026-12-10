using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Ai;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai;

/// <summary>
/// Sends one queued job to the AI service (runs in a system-scoped DI scope, never in an HTTP request).
/// The job is claimed (<c>Queued → Processing</c>, pseudonym map stored) <b>before</b> the HTTP call, so a fast callback
/// always finds it; <c>Status</c> is a concurrency token, so a concurrent claim or callback wins cleanly.
/// </summary>
internal sealed partial class AiJobDispatcher(
    ApecShieldDbContext db,
    AiRequestLoader loader,
    IAiServiceClient client,
    AiJobEvents events,
    IOptions<AiServiceOptions> options,
    TimeProvider time,
    ILogger<AiJobDispatcher> logger)
{
    /// <returns><c>true</c> when the AI service accepted the job.</returns>
    public async Task<bool> DispatchAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var job = await db.AiJobs.SingleOrDefaultAsync(j => j.Id == jobId, cancellationToken);
        if (job is null || !job.IsDueForDispatch(time.GetUtcNow()))
        {
            return false;
        }

        PreparedAiRequest? prepared;
        try
        {
            prepared = await loader.PrepareAsync(job, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogPreparationFailed(logger, ex, job.Id, job.DispatchAttempts + 1);
            await PreparationFailedAsync(jobId, cancellationToken);
            return false;
        }

        if (prepared is null)
        {
            job.Fail(AiErrors.InputMissing, time.GetUtcNow());
            await FinishAsync(job, cancellationToken);
            return false;
        }

        job.BeginDispatch(prepared.PseudonymMapJson, time.GetUtcNow());
        if (!await TrySaveAsync(cancellationToken))
        {
            return false; // claimed by another dispatcher
        }

        var outcome = await prepared.Send(client, cancellationToken);
        if (outcome == AiSubmitOutcome.Accepted)
        {
            return true;
        }

        await db.Entry(job).ReloadAsync(cancellationToken);
        if (job.Status != AiJobStatus.Processing)
        {
            return false; // a callback arrived meanwhile
        }

        if (outcome == AiSubmitOutcome.Rejected)
        {
            job.Fail(AiErrors.RequestRejected, time.GetUtcNow());
        }
        else if (job.DispatchFailed(TimeSpan.FromSeconds(options.Value.DispatchRetryBaseSeconds), time.GetUtcNow()))
        {
            LogRetry(logger, job.Id, job.DispatchAttempts, job.NextDispatchAt);
            await TrySaveAsync(cancellationToken);
            return false;
        }

        await FinishAsync(job, cancellationToken);
        return false;
    }

    /// <summary>Counts the failed preparation on a fresh copy of the job; fails it after the last attempt.</summary>
    private async Task PreparationFailedAsync(Guid jobId, CancellationToken cancellationToken)
    {
        db.ChangeTracker.Clear();
        var job = await db.AiJobs.SingleAsync(j => j.Id == jobId, cancellationToken);
        var now = time.GetUtcNow();
        if (!job.IsDueForDispatch(now))
        {
            return;
        }

        if (job.PreparationFailed(TimeSpan.FromSeconds(options.Value.DispatchRetryBaseSeconds), now))
        {
            await TrySaveAsync(cancellationToken);
        }
        else
        {
            await FinishAsync(job, cancellationToken);
        }
    }

    private async Task FinishAsync(AiJob job, CancellationToken cancellationToken)
    {
        LogFailed(logger, job.Id, job.ErrorCode);
        events.Finished(job);
        if (await TrySaveAsync(cancellationToken))
        {
            await events.NotifyAsync(job, cancellationToken);
        }
    }

    private async Task<bool> TrySaveAsync(CancellationToken cancellationToken)
    {
        try
        {
            await db.SaveChangesAsync(cancellationToken);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            return false;
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI job {JobId} not dispatched (try {Attempt}); next try at {NextAt}")]
    private static partial void LogRetry(ILogger logger, Guid jobId, int attempt, DateTimeOffset? nextAt);

    [LoggerMessage(Level = LogLevel.Error, Message = "AI job {JobId} could not be prepared (try {Attempt})")]
    private static partial void LogPreparationFailed(ILogger logger, Exception exception, Guid jobId, int attempt);

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI job {JobId} failed with {ErrorCode}")]
    private static partial void LogFailed(ILogger logger, Guid jobId, string? errorCode);
}
