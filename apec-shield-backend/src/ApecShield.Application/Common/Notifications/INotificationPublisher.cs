namespace ApecShield.Application.Common.Notifications;

/// <summary>
/// Publishes user notifications (grades published, appeal resolved, …). Backend prompt 14 replaces the logging
/// implementation with the outbox, in-app and e-mail channels; callers do not change. Payloads hold identifiers only.
/// </summary>
public interface INotificationPublisher
{
    Task PublishAsync(NotificationMessage message, CancellationToken cancellationToken);
}
