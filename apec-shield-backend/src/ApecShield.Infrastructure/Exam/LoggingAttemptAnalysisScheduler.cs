using ApecShield.Application.Features.Exam;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Placeholder until the AI service integration (backend prompt 07) queues real analysis jobs:
/// records that an attempt is ready for analysis. Never fails the exam flow.
/// </summary>
internal sealed partial class LoggingAttemptAnalysisScheduler(ILogger<LoggingAttemptAnalysisScheduler> logger)
    : IAttemptAnalysisScheduler
{
    public void Enqueue(Guid attemptId) => LogReady(logger, attemptId);

    [LoggerMessage(Level = LogLevel.Information, Message = "Attempt {AttemptId} is ready for integrity analysis")]
    private static partial void LogReady(ILogger logger, Guid attemptId);
}
