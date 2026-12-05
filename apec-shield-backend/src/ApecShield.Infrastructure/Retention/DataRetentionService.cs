using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Retention;

/// <summary>Runs <see cref="DataRetentionJob"/> shortly after start-up and then every <c>Retention:IntervalHours</c>.</summary>
internal sealed partial class DataRetentionService(
    DataRetentionJob job,
    IOptions<RetentionOptions> options,
    TimeProvider time,
    ILogger<DataRetentionService> logger) : BackgroundService
{
    private static readonly TimeSpan StartDelay = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.BackgroundEnabled)
        {
            return;
        }

        await Task.Delay(StartDelay, time, stoppingToken);
        using var timer = new PeriodicTimer(TimeSpan.FromHours(options.Value.IntervalHours), time);
        do
        {
            try
            {
                var result = await job.RunAsync(stoppingToken);
                LogPurged(logger, result.ViolationEvents, result.QuestionVisits, result.RefreshTokens, result.DocumentContents,
                    result.Notifications, result.OutboxMessages, result.DataExports, result.AnonymisedAccounts);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(logger, ex);
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Information,
        Message = "Retention purge: {Violations} violation events, {Visits} question visits, {Tokens} refresh tokens, {Documents} expired document PDFs, "
            + "{Notifications} notifications, {Outbox} outbox messages, {Exports} expired data exports, {Accounts} anonymised accounts")]
    private static partial void LogPurged(ILogger logger, int violations, int visits, int tokens, int documents, int notifications,
        int outbox, int exports, int accounts);

    [LoggerMessage(Level = LogLevel.Error, Message = "Retention purge failed; retrying on the next run")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
