using ApecShield.Infrastructure.Sessions;
using Microsoft.Extensions.Time.Testing;

namespace ApecShield.UnitTests.Sessions;

public sealed class PinThrottleTests
{
    private readonly FakeTimeProvider _time = new(new DateTimeOffset(2026, 9, 1, 9, 0, 0, TimeSpan.Zero));

    [Fact]
    public void FivePerMinute_ThenRefusedUntilTheMinutePasses()
    {
        var throttle = new PinThrottle(_time);
        var student = Guid.NewGuid();
        for (var i = 0; i < PinThrottle.PerMinute; i++)
        {
            throttle.TryEnter(student).ShouldBeTrue();
        }

        throttle.TryEnter(student).ShouldBeFalse();
        throttle.TryEnter(Guid.NewGuid()).ShouldBeTrue(); // per student

        _time.Advance(TimeSpan.FromMinutes(1));
        throttle.TryEnter(student).ShouldBeTrue();
    }

    [Fact]
    public void TenFailures_LockForFiveMinutes()
    {
        var throttle = new PinThrottle(_time);
        var student = Guid.NewGuid();
        for (var i = 0; i < PinThrottle.FailuresBeforeLock; i++)
        {
            throttle.Failed(student);
        }

        throttle.TryEnter(student).ShouldBeFalse();
        _time.Advance(PinThrottle.LockFor - TimeSpan.FromSeconds(1));
        throttle.TryEnter(student).ShouldBeFalse();
        _time.Advance(TimeSpan.FromSeconds(2));
        throttle.TryEnter(student).ShouldBeTrue();
    }

    [Fact]
    public void Success_ResetsTheFailureCount()
    {
        var throttle = new PinThrottle(_time);
        var student = Guid.NewGuid();
        for (var i = 0; i < PinThrottle.FailuresBeforeLock - 1; i++)
        {
            throttle.Failed(student);
        }

        throttle.Succeeded(student);
        throttle.Failed(student);

        throttle.TryEnter(student).ShouldBeTrue();
    }
}
