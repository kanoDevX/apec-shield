namespace ApecShield.Application.Common.Notifications;

/// <summary>
/// Raises a user notification (F16). The event is added to the caller's unit of work as an outbox message, so it is
/// saved in the same transaction as the change that caused it — call it before <c>SaveChanges</c>. Payloads hold
/// identifiers only, never names, scores or answers.
/// </summary>
public interface INotificationPublisher
{
    void Publish(NotificationMessage message);
}
