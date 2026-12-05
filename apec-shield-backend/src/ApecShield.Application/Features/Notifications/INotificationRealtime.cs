namespace ApecShield.Application.Features.Notifications;

/// <summary>Pushes a new in-app notification and the unread counter to the user's open clients (<c>/hubs/notifications</c>).</summary>
public interface INotificationRealtime
{
    Task NotifyAsync(Guid userId, NotificationDto notification, int unread, CancellationToken cancellationToken);

    Task UnreadChangedAsync(Guid userId, int unread, CancellationToken cancellationToken);
}
