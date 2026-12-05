using ApecShield.Domain.Notifications;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>A delivery channel. Delivery must be idempotent: a message may be dispatched more than once.</summary>
internal interface INotificationChannel
{
    NotificationChannel Kind { get; }

    Task DeliverAsync(OutboxMessage message, IReadOnlyDictionary<string, string> payload, IReadOnlyList<NotificationRecipient> recipients,
        CancellationToken cancellationToken);
}
