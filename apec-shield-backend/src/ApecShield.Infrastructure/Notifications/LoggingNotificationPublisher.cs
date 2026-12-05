using ApecShield.Application.Common.Notifications;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>
/// Until the outbox and delivery channels of backend prompt 14 exist, notifications are written to the log (type,
/// recipient count and identifiers only — never names or scores).
/// </summary>
internal sealed partial class LoggingNotificationPublisher(ILogger<LoggingNotificationPublisher> logger) : INotificationPublisher
{
    public Task PublishAsync(NotificationMessage message, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(message);
        if (logger.IsEnabled(LogLevel.Information))
        {
            var payload = string.Join(',', message.Payload.Select(p => $"{p.Key}={p.Value}"));
            LogNotification(message.Type, message.UserIds.Count, payload);
        }

        return Task.CompletedTask;
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Notification {Type} for {Recipients} user(s): {Payload}")]
    private partial void LogNotification(string type, int recipients, string payload);
}
