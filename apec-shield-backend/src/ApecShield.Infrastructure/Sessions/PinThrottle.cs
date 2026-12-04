using System.Collections.Concurrent;

namespace ApecShield.Infrastructure.Sessions;

/// <summary>
/// PIN entries per student (F07): at most 5 per minute; after 10 failures in a row the student is locked out of
/// joining for 5 minutes. In memory per server, like the access-code throttle.
/// </summary>
internal sealed class PinThrottle(TimeProvider time)
{
    public const int PerMinute = 5;
    public const int FailuresBeforeLock = 10;
    public static readonly TimeSpan LockFor = TimeSpan.FromMinutes(5);

    private readonly ConcurrentDictionary<Guid, State> _states = new();

    /// <summary>Counts an entry; <c>false</c> when the student is over the rate or locked.</summary>
    public bool TryEnter(Guid studentId)
    {
        var now = time.GetUtcNow();
        var state = _states.GetOrAdd(studentId, _ => new State());
        lock (state)
        {
            if (state.LockedUntil is { } until && now < until)
            {
                return false;
            }

            while (state.Recent.Count > 0 && now - state.Recent.Peek() >= TimeSpan.FromMinutes(1))
            {
                state.Recent.Dequeue();
            }

            if (state.Recent.Count >= PerMinute)
            {
                return false;
            }

            state.Recent.Enqueue(now);
            return true;
        }
    }

    public void Failed(Guid studentId)
    {
        var state = _states.GetOrAdd(studentId, _ => new State());
        lock (state)
        {
            state.Failures++;
            if (state.Failures >= FailuresBeforeLock)
            {
                state.LockedUntil = time.GetUtcNow() + LockFor;
                state.Failures = 0;
            }
        }
    }

    public void Succeeded(Guid studentId)
    {
        if (_states.TryGetValue(studentId, out var state))
        {
            lock (state)
            {
                state.Failures = 0;
            }
        }
    }

    private sealed class State
    {
        public Queue<DateTimeOffset> Recent { get; } = new();

        public int Failures { get; set; }

        public DateTimeOffset? LockedUntil { get; set; }
    }
}
