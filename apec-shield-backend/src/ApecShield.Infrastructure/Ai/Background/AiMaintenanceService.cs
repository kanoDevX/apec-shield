using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai.Background;

/// <summary>
/// Runs <see cref="AiJobRunner.RunMaintenanceAsync"/> every <c>MaintenanceIntervalSeconds</c>, or earlier when an
/// attempt finishes (<see cref="AiWorkSignal"/>).
/// </summary>
internal sealed class AiMaintenanceService(
    AiJobRunner runner,
    AiWorkSignal signal,
    IOptions<AiServiceOptions> options) : BackgroundService
{
    /// <summary>Debounce after a signal, so a burst of submissions is planned in one pass.</summary>
    private static readonly TimeSpan SignalDelay = TimeSpan.FromSeconds(2);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.BackgroundEnabled)
        {
            return;
        }

        var interval = TimeSpan.FromSeconds(options.Value.MaintenanceIntervalSeconds);
        while (!stoppingToken.IsCancellationRequested)
        {
            await runner.RunMaintenanceAsync(stoppingToken);
            if (await signal.WaitAsync(interval, stoppingToken))
            {
                await Task.Delay(SignalDelay, stoppingToken);
            }
        }
    }
}
