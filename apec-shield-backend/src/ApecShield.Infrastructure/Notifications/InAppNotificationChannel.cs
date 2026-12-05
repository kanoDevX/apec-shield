using ApecShield.Application.Features.Notifications;
using ApecShield.Domain.Notifications;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>
/// Stores a <see cref="Notification"/> per recipient (skipping users who already have one for this message) and pushes it
/// with the unread counter over SignalR. The push is best effort: the notification centre reloads from the database.
/// </summary>
internal sealed partial class InAppNotificationChannel(
    ApecShieldDbContext db,
    INotificationRealtime realtime,
    TimeProvider time,
    ILogger<InAppNotificationChannel> logger) : INotificationChannel
{
    public NotificationChannel Kind => NotificationChannel.InApp;

    public async Task DeliverAsync(OutboxMessage message, IReadOnlyDictionary<string, string> payload,
        IReadOnlyList<NotificationRecipient> recipients, CancellationToken cancellationToken)
    {
        var wanted = recipients.Where(r => r.InApp).Select(r => r.UserId).ToList();
        if (wanted.Count == 0)
        {
            return;
        }

        var existing = await db.Notifications.Where(n => n.SourceMessageId == message.Id).Select(n => n.UserId).ToListAsync(cancellationToken);
        var payloadJson = OutboxEnvelope.PayloadJson(payload);
        var now = time.GetUtcNow();
        var added = wanted.Except(existing).Select(u => Notification.Create(u, message.Type, payloadJson, message.Id, now)).ToList();
        if (added.Count == 0)
        {
            return;
        }

        db.Notifications.AddRange(added);
        await db.SaveChangesAsync(cancellationToken);
        Observability.ApecTelemetry.NotificationsDelivered.Add(added.Count, new KeyValuePair<string, object?>("channel", "InApp"));
        await PushAsync(added, payload, cancellationToken);
    }

    private async Task PushAsync(IReadOnlyList<Notification> added, IReadOnlyDictionary<string, string> payload,
        CancellationToken cancellationToken)
    {
        var users = added.Select(n => n.UserId).ToList();
        var unread = await db.Notifications.Where(n => users.Contains(n.UserId) && n.ReadAt == null)
            .GroupBy(n => n.UserId).Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        foreach (var notification in added)
        {
            try
            {
                await realtime.NotifyAsync(notification.UserId,
                    new NotificationDto(notification.Id, notification.Type, payload, notification.CreatedAt, null),
                    unread.GetValueOrDefault(notification.UserId), cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogPushFailed(ex, notification.Type);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Real-time push of a {Type} notification failed; it stays in the notification centre")]
    private partial void LogPushFailed(Exception exception, string type);
}
