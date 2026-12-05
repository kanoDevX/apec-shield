using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Features.Monitoring;
using ApecShield.Domain.Ai;

namespace ApecShield.Infrastructure.Ai;

/// <summary>Audit record and teacher notification when a job reaches a final state.</summary>
internal sealed class AiJobEvents(IAuditLogger audit, IMonitorNotifier monitor, INotificationPublisher notifications)
{
    /// <summary>Adds the audit record to the unit of work (call before saving).</summary>
    public void Finished(AiJob job, int reportCount = 0)
    {
        ArgumentNullException.ThrowIfNull(job);
        audit.Add(job.Status == AiJobStatus.Completed ? AuditActions.AiJobCompleted : AuditActions.AiJobFailed,
            nameof(AiJob), job.Id.ToString(),
            new { Type = job.Type.ToString(), job.TestId, job.ErrorCode, job.ModelUsed, Reports = reportCount },
            actorId: null);
        Observability.ApecTelemetry.AiJobs.Add(1, new KeyValuePair<string, object?>("type", job.Type.ToString()),
            new KeyValuePair<string, object?>("status", job.Status.ToString()));
        if (!job.IsAutomatic)
        {
            notifications.Publish(new NotificationMessage(NotificationTypes.AiJobCompleted, [job.RequestedById],
                NotificationPayload.Of(("jobId", job.Id), ("type", job.Type), ("status", job.Status))));
        }
    }

    /// <summary>Pushes <c>AiJobCompleted</c> to the requesting teacher (after the save committed).</summary>
    public Task NotifyAsync(AiJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        return monitor.AiJobCompletedAsync(job.RequestedById,
            new AiJobCompletedMessage(job.Id, job.Type, job.Status, job.TestId), cancellationToken);
    }
}
