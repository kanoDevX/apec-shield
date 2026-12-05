using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>Runs <see cref="OutboxDispatcher"/> every <c>Notifications:PollSeconds</c> (disabled with <c>Notifications:BackgroundEnabled</c>).</summary>
internal sealed partial class OutboxDispatcherService(
    OutboxDispatcher dispatcher,
    IOptions<NotificationOptions> options,
    TimeProvider time,
    ILogger<OutboxDispatcherService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.BackgroundEnabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.PollSeconds), time);
        do
        {
            try
            {
                while (await dispatcher.DispatchDueAsync(stoppingToken) == options.Value.BatchSize)
                {
                    // a full batch: there may be more due right now
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Outbox dispatch round failed")]
    private partial void LogFailed(Exception exception);
}
