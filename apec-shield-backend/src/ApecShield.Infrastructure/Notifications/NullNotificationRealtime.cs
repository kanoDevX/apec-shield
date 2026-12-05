using ApecShield.Application.Features.Notifications;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>Used when no SignalR host is present (the API host replaces it).</summary>
internal sealed class NullNotificationRealtime : INotificationRealtime
{
    public Task NotifyAsync(Guid userId, NotificationDto notification, int unread, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task UnreadChangedAsync(Guid userId, int unread, CancellationToken cancellationToken) => Task.CompletedTask;
}
