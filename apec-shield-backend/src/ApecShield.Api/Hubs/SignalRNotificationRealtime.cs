using ApecShield.Application.Features.Notifications;
using Microsoft.AspNetCore.SignalR;

namespace ApecShield.Api.Hubs;

/// <summary><see cref="INotificationRealtime"/> over the notification hub.</summary>
internal sealed class SignalRNotificationRealtime(IHubContext<NotificationHub, INotificationClient> hub) : INotificationRealtime
{
    public Task NotifyAsync(Guid userId, NotificationDto notification, int unread, CancellationToken cancellationToken) =>
        hub.Clients.Group(NotificationHub.GroupFor(userId)).Notification(notification, unread);

    public Task UnreadChangedAsync(Guid userId, int unread, CancellationToken cancellationToken) =>
        hub.Clients.Group(NotificationHub.GroupFor(userId)).Unread(unread);
}
