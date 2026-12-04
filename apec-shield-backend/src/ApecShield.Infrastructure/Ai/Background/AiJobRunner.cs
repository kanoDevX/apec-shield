using ApecShield.Domain.Ai;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Ai.Background;

/// <summary>
/// Entry point of all background AI work. Every step runs in its own system-scoped DI scope. The hosted services call
/// <see cref="RunMaintenanceAsync"/> and <see cref="DispatchAsync"/>; tests call the steps directly.
/// </summary>
internal sealed partial class AiJobRunner(IServiceScopeFactory scopes, AiDispatchQueue queue, TimeProvider time,
    ILogger<AiJobRunner> logger)
{
    private const int DueBatchSize = 100;

    /// <summary>Queues the automatic analyses that became due.</summary>
    public Task<int> PlanAsync(CancellationToken cancellationToken) =>
        InSystemScopeAsync<AiAnalysisPlanner, int>((planner, ct) => planner.PlanAsync(ct), cancellationToken);

    public Task<bool> DispatchAsync(Guid jobId, CancellationToken cancellationToken) =>
        InSystemScopeAsync<AiJobDispatcher, bool>((dispatcher, ct) => dispatcher.DispatchAsync(jobId, ct), cancellationToken);

    /// <summary>Dispatches every due job in this call (tests; the service hands them to the queue instead).</summary>
    public async Task<int> DispatchDueAsync(CancellationToken cancellationToken)
    {
        var accepted = 0;
        foreach (var id in await DueJobIdsAsync(cancellationToken))
        {
            accepted += await DispatchAsync(id, cancellationToken) ? 1 : 0;
        }

        return accepted;
    }

    public Task<int> CheckStaleAsync(CancellationToken cancellationToken) =>
        InSystemScopeAsync<AiStaleJobChecker, int>((checker, ct) => checker.CheckAsync(ct), cancellationToken);

    public Task<int> CleanUpAsync(CancellationToken cancellationToken) =>
        InSystemScopeAsync<AiImportFileCleaner, int>((cleaner, ct) => cleaner.CleanAsync(ct), cancellationToken);

    /// <summary>One maintenance pass; a failing step is logged and does not stop the others.</summary>
    public async Task RunMaintenanceAsync(CancellationToken cancellationToken)
    {
        await StepAsync("plan", PlanAsync, cancellationToken);
        await StepAsync("queue", async ct =>
        {
            var due = await DueJobIdsAsync(ct);
            foreach (var id in due)
            {
                queue.Enqueue(id);
            }

            return due.Count;
        }, cancellationToken);
        await StepAsync("stale", CheckStaleAsync, cancellationToken);
        await StepAsync("cleanup", CleanUpAsync, cancellationToken);
    }

    private async Task<IReadOnlyList<Guid>> DueJobIdsAsync(CancellationToken cancellationToken)
    {
        await using var scope = SystemScope();
        var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
        var now = time.GetUtcNow();
        return await db.AiJobs.Where(j => j.Status == AiJobStatus.Queued && (j.NextDispatchAt == null || j.NextDispatchAt <= now))
            .OrderBy(j => j.CreatedAt).Select(j => j.Id).Take(DueBatchSize).ToListAsync(cancellationToken);
    }

    private async Task StepAsync(string step, Func<CancellationToken, Task<int>> work, CancellationToken cancellationToken)
    {
        try
        {
            var count = await work(cancellationToken);
            if (count > 0)
            {
                LogStep(logger, step, count);
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogStepFailed(logger, ex, step);
        }
    }

    private async Task<TResult> InSystemScopeAsync<TService, TResult>(Func<TService, CancellationToken, Task<TResult>> work,
        CancellationToken cancellationToken)
        where TService : notnull
    {
        await using var scope = SystemScope();
        return await work(scope.ServiceProvider.GetRequiredService<TService>(), cancellationToken);
    }

    private AsyncServiceScope SystemScope()
    {
        var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        return scope;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "AI maintenance step {Step}: {Count} item(s)")]
    private static partial void LogStep(ILogger logger, string step, int count);

    [LoggerMessage(Level = LogLevel.Error, Message = "AI maintenance step {Step} failed; retrying on the next run")]
    private static partial void LogStepFailed(ILogger logger, Exception exception, string step);
}
