using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai.Background;

/// <summary>Sends queued jobs to the AI service one at a time (the AI service queues and throttles on its side).</summary>
internal sealed partial class AiDispatchService(
    AiDispatchQueue queue,
    AiJobRunner runner,
    IOptions<AiServiceOptions> options,
    ILogger<AiDispatchService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.BackgroundEnabled)
        {
            return;
        }

        await foreach (var jobId in queue.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await runner.DispatchAsync(jobId, stoppingToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(logger, ex, jobId);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Error, Message = "Dispatching AI job {JobId} failed; the maintenance sweep retries it")]
    private static partial void LogFailed(ILogger logger, Exception exception, Guid jobId);
}
