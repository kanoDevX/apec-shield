using System.Collections.Concurrent;
using ApecShield.Application.Common.Options;
using ApecShield.Domain.Attempts;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Caps stored log-only events per attempt and type per minute. Events above the cap are counted, and
/// the count is attached to the next stored event of that type (<c>suppressedBefore</c>), so a
/// flood (e.g. a held-down blocked shortcut) is summarised instead of filling the table.
/// </summary>
internal sealed class LogOnlyEventLimiter(IOptions<ExamOptions> options, TimeProvider time)
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    private readonly ConcurrentDictionary<(Guid, ViolationType), Bucket> _buckets = new();

    /// <summary>Returns whether to store the event; <paramref name="suppressedBefore"/> is the number dropped since the last stored one.</summary>
    public bool TryAcquire(Guid attemptId, ViolationType type, out int suppressedBefore)
    {
        var now = time.GetUtcNow();
        var bucket = _buckets.GetOrAdd((attemptId, type), _ => new Bucket());
        lock (bucket)
        {
            if (now - bucket.WindowStart >= Window)
            {
                bucket.WindowStart = now;
                bucket.Count = 0;
            }

            if (bucket.Count >= options.Value.LogOnlyEventsPerMinute)
            {
                bucket.Suppressed++;
                suppressedBefore = 0;
                return false;
            }

            bucket.Count++;
            suppressedBefore = bucket.Suppressed;
            bucket.Suppressed = 0;
            PruneIfLarge(now);
            return true;
        }
    }

    private void PruneIfLarge(DateTimeOffset now)
    {
        if (_buckets.Count < 10_000)
        {
            return;
        }

        foreach (var (key, bucket) in _buckets)
        {
            if (now - bucket.WindowStart > TimeSpan.FromHours(1))
            {
                _buckets.TryRemove(key, out _);
            }
        }
    }

    private sealed class Bucket
    {
        public DateTimeOffset WindowStart { get; set; } = DateTimeOffset.MinValue;

        public int Count { get; set; }

        public int Suppressed { get; set; }
    }
}
