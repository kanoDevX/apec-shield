namespace ApecShield.Domain.Notifications;

/// <summary>
/// Marks a message as delivered to a user over an external channel (e-mail), so a message dispatched again is not sent
/// again. In-app delivery uses the unique key of <see cref="Notification"/> instead.
/// </summary>
public sealed class NotificationDelivery
{
    private NotificationDelivery()
    {
    }

    public Guid MessageId { get; private set; }

    public Guid UserId { get; private set; }

    public NotificationChannel Channel { get; private set; }

    public DateTimeOffset DeliveredAt { get; private set; }

    public static NotificationDelivery Create(Guid messageId, Guid userId, NotificationChannel channel, DateTimeOffset now) => new()
    {
        MessageId = messageId,
        UserId = userId,
        Channel = channel,
        DeliveredAt = now,
    };
}
