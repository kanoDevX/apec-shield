using ApecShield.Domain.Common;

namespace ApecShield.Domain.Notifications;

/// <summary>A user's choice for one event type and channel. Without a row the event type's default applies.</summary>
public sealed class NotificationPreference
{
    private NotificationPreference()
    {
        EventType = string.Empty;
    }

    public Guid UserId { get; private set; }

    public string EventType { get; private set; }

    public NotificationChannel Channel { get; private set; }

    public bool Enabled { get; private set; }

    public static NotificationPreference Create(Guid userId, string eventType, NotificationChannel channel, bool enabled) => new()
    {
        UserId = Guard.NotEmpty(userId, "NOTIFICATION_USER_REQUIRED"),
        EventType = Guard.NotBlank(eventType, "NOTIFICATION_TYPE_INVALID", DomainLimits.EventType),
        Channel = channel,
        Enabled = enabled,
    };

    public void Set(bool enabled) => Enabled = enabled;
}
