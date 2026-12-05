using System.Diagnostics;
using ApecShield.Domain.Notifications;
using ApecShield.Infrastructure.Observability;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>
/// Delivers due outbox messages at least once (F16). Each message is handled in its own scope under the System session:
/// recipients are resolved, every channel delivers idempotently, then the message is marked processed. A failure schedules
/// a retry with back-off; the tenth failure dead-letters the message. Several instances may run: consumers tolerate
/// duplicates (unique keys), so no distributed lock is needed.
/// </summary>
public sealed partial class OutboxDispatcher(
    IServiceScopeFactory scopes,
    IOptions<NotificationOptions> options,
    TimeProvider time,
    ILogger<OutboxDispatcher> logger)
{
    /// <summary>Delivers one batch of due messages; returns how many were attempted.</summary>
    public async Task<int> DispatchDueAsync(CancellationToken cancellationToken)
    {
        List<Guid> due;
        await using (var scope = scopes.CreateAsyncScope())
        {
            scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
            var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
            var now = time.GetUtcNow();
            due = await db.OutboxMessages.AsNoTracking()
                .Where(m => m.ProcessedAt == null && m.DeadLetteredAt == null && m.NextAttemptAt <= now)
                .OrderBy(m => m.NextAttemptAt).Take(options.Value.BatchSize).Select(m => m.Id).ToListAsync(cancellationToken);
        }

        foreach (var id in due)
        {
            await DispatchAsync(id, cancellationToken);
        }

        return due.Count;
    }

    private async Task DispatchAsync(Guid id, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
        var message = await db.OutboxMessages.SingleOrDefaultAsync(m => m.Id == id, cancellationToken);
        if (message is not { IsPending: true })
        {
            return;
        }

        using var activity = StartActivity(message);
        try
        {
            await DeliverAsync(scope.ServiceProvider, message, cancellationToken);
            message.MarkProcessed(time.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            activity?.SetStatus(ActivityStatusCode.Error, ex.GetType().Name);
            db.ChangeTracker.Clear();
            var failed = await db.OutboxMessages.SingleAsync(m => m.Id == id, cancellationToken);
            failed.Fail($"{ex.GetType().Name}: {ex.Message}", time.GetUtcNow());
            await db.SaveChangesAsync(cancellationToken);
            var dead = failed.DeadLetteredAt is not null;
            ApecTelemetry.OutboxFailures.Add(1, new KeyValuePair<string, object?>("dead", dead));
            if (dead)
            {
                LogDeadLettered(ex, failed.Type, failed.Id, failed.Attempts);
            }
            else
            {
                LogRetry(ex, failed.Type, failed.Id, failed.Attempts);
            }
        }
    }

    private static async Task DeliverAsync(IServiceProvider services, OutboxMessage message, CancellationToken cancellationToken)
    {
        var envelope = OutboxEnvelope.Deserialize(message.PayloadJson);
        var recipients = await services.GetRequiredService<NotificationRecipients>().ResolveAsync(message.Type, envelope, cancellationToken);
        if (recipients.Count == 0)
        {
            return;
        }

        foreach (var channel in services.GetServices<INotificationChannel>())
        {
            await channel.DeliverAsync(message, envelope.Payload, recipients, cancellationToken);
        }
    }

    /// <summary>Continues the trace of the request that raised the event (stored W3C traceparent).</summary>
    private static Activity? StartActivity(OutboxMessage message)
    {
        _ = ActivityContext.TryParse(message.TraceParent, null, out var parent); // no parent when absent or malformed
        var activity = ApecTelemetry.Source.StartActivity("outbox.dispatch", ActivityKind.Consumer, parent);
        activity?.SetTag("apec.event.type", message.Type);
        activity?.SetTag("apec.outbox.attempt", message.Attempts + 1);
        return activity;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Outbox message {Type} {MessageId} failed (attempt {Attempts}); will retry")]
    private partial void LogRetry(Exception exception, string type, Guid messageId, int attempts);

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox message {Type} {MessageId} dead-lettered after {Attempts} attempts")]
    private partial void LogDeadLettered(Exception exception, string type, Guid messageId, int attempts);
}
