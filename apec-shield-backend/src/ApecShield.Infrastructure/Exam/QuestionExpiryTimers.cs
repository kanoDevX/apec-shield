using System.Collections.Concurrent;
using ApecShield.Application.Features.Exam;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Pushes <c>QuestionExpired</c> when a timed question's deadline passes, so an idle client still advances (F06).
/// One timer per attempt (linear navigation serves one question at a time); a newer question replaces it. Timers live
/// in this process only: after a restart the client relies on <c>questionDeadlineAt</c> of the question it shows, and
/// the server refuses late answers either way.
/// </summary>
internal sealed partial class QuestionExpiryTimers(TimeProvider time, IExamNotifier notifier, ILogger<QuestionExpiryTimers> logger)
    : IDisposable
{
    private readonly ConcurrentDictionary<Guid, ITimer> _timers = new();

    public void Schedule(Guid attemptId, int position, DateTimeOffset deadlineAt)
    {
        var due = deadlineAt - time.GetUtcNow();
        ITimer? timer = null;
        timer = time.CreateTimer(_ => Fire(attemptId, position, timer!), null, due < TimeSpan.Zero ? TimeSpan.Zero : due, Timeout.InfiniteTimeSpan);
        if (_timers.TryGetValue(attemptId, out var previous))
        {
            previous.Dispose();
        }

        _timers[attemptId] = timer;
    }

    public void Dispose()
    {
        foreach (var timer in _timers.Values)
        {
            timer.Dispose();
        }

        _timers.Clear();
    }

    private void Fire(Guid attemptId, int position, ITimer timer)
    {
        _timers.TryRemove(new KeyValuePair<Guid, ITimer>(attemptId, timer));
        timer.Dispose();
        _ = PushAsync(attemptId, position);
    }

    private async Task PushAsync(Guid attemptId, int position)
    {
        try
        {
            await notifier.QuestionExpiredAsync(attemptId, position, CancellationToken.None);
        }
        catch (Exception ex)
        {
            LogPushFailed(logger, ex);
        }
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "The question-expired push could not be delivered")]
    private static partial void LogPushFailed(ILogger logger, Exception exception);
}
