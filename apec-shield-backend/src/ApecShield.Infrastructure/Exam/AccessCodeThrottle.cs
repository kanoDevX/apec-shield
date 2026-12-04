using System.Collections.Concurrent;
using ApecShield.Application.Common.Options;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Exam;

/// <summary>Failed access-code entries per student and test: 5 per 10 minutes by default (sliding window).</summary>
internal sealed class AccessCodeThrottle(IOptions<ExamOptions> options, TimeProvider time)
{
    private readonly ConcurrentDictionary<(Guid, Guid), Queue<DateTimeOffset>> _failures = new();

    public bool IsBlocked(Guid studentId, Guid testId)
    {
        if (!_failures.TryGetValue((studentId, testId), out var failures))
        {
            return false;
        }

        lock (failures)
        {
            Trim(failures);
            return failures.Count >= options.Value.AccessCodeAttempts;
        }
    }

    public void RecordFailure(Guid studentId, Guid testId)
    {
        var failures = _failures.GetOrAdd((studentId, testId), _ => new Queue<DateTimeOffset>());
        lock (failures)
        {
            Trim(failures);
            failures.Enqueue(time.GetUtcNow());
        }
    }

    private void Trim(Queue<DateTimeOffset> failures)
    {
        var cutoff = time.GetUtcNow() - TimeSpan.FromMinutes(options.Value.AccessCodeWindowMinutes);
        while (failures.Count > 0 && failures.Peek() < cutoff)
        {
            failures.Dequeue();
        }
    }
}
