using ApecShield.Application.Common.Options;
using ApecShield.Application.Features.Exam;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Hosts the two exam sweeps (spec BE05 §6): the deadline enforcer and the heartbeat watchdog, every
/// <c>Exam:SweepIntervalSeconds</c> (5 s) on a <see cref="PeriodicTimer"/> driven by <see cref="TimeProvider"/>.
/// With a 5 s grace and a 5 s interval an expired attempt is auto-submitted at most 10 s after its deadline.
/// </summary>
internal sealed partial class ExamSweepService(
    IAttemptSweeper sweeper,
    IOptions<ExamOptions> options,
    TimeProvider time,
    ILogger<ExamSweepService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.BackgroundSweepsEnabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromSeconds(options.Value.SweepIntervalSeconds), time);
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            try
            {
                var submitted = await sweeper.EnforceDeadlinesAsync(stoppingToken);
                var lost = await sweeper.DetectLostConnectionsAsync(stoppingToken);
                if (submitted + lost > 0)
                {
                    LogSwept(logger, submitted, lost);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogFailed(logger, ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Exam sweep: {Submitted} auto-submitted, {Lost} ended for lost connection")]
    private static partial void LogSwept(ILogger logger, int submitted, int lost);

    [LoggerMessage(Level = LogLevel.Error, Message = "Exam sweep failed; retrying on the next tick")]
    private static partial void LogFailed(ILogger logger, Exception exception);
}
