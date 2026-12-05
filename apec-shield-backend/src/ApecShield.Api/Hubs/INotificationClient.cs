using ApecShield.Application.Features.Notifications;

namespace ApecShield.Api.Hubs;

/// <summary>Messages of <c>/hubs/notifications</c>.</summary>
public interface INotificationClient
{
    Task Notification(NotificationDto notification, int unread);

    Task Unread(int unread);
}
