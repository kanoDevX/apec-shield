using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Real-time pushes collected during a unit of work and sent only after it committed, so a client is
/// never told about a termination that was rolled back. A failed push never fails the request.
/// </summary>
internal sealed partial class ExamPushes(IExamNotifier notifier, ILogger<ExamPushes> logger)
{
    private readonly List<Func<CancellationToken, Task>> _pending = [];

    public void Terminated(Guid attemptId, AttemptStatus status, string code) =>
        _pending.Add(ct => notifier.AttemptTerminatedAsync(attemptId, status, code, ct));

    public void Warning(Guid attemptId, ViolationType type, int warningsLeft) =>
        _pending.Add(ct => notifier.WarningAsync(attemptId, type, warningsLeft, ct));

    public void Reset() => _pending.Clear();

    public async Task FlushAsync(CancellationToken cancellationToken)
    {
        var pending = _pending.ToList();
        _pending.Clear();
        foreach (var push in pending)
        {
            try
            {
                await push(cancellationToken);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                LogPushFailed(logger, ex);
            }
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "An exam push notification could not be delivered")]
    private static partial void LogPushFailed(ILogger logger, Exception exception);
}
