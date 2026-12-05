using System.Diagnostics;
using ApecShield.Application.Common.Notifications;
using ApecShield.Domain.Notifications;
using ApecShield.Infrastructure.Persistence;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>
/// Adds the event to the caller's unit of work as an <see cref="OutboxMessage"/> (saved with the caller's changes, or not
/// at all). The current W3C trace context is stored so delivery continues the same trace.
/// </summary>
internal sealed class OutboxNotificationPublisher(ApecShieldDbContext db, TimeProvider time) : INotificationPublisher
{
    public void Publish(NotificationMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        var traceParent = Activity.Current is { IdFormat: ActivityIdFormat.W3C } activity ? activity.Id : null;
        db.OutboxMessages.Add(OutboxMessage.Create(message.Type, OutboxEnvelope.Serialize(message), time.GetUtcNow(), traceParent));
    }
}
