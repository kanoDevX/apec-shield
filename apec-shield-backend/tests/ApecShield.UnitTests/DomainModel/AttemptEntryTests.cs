using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;

namespace ApecShield.UnitTests.DomainModel;

public sealed class AttemptEntryTests
{
    private static readonly DateTimeOffset Start = AttemptFactory.Start;

    private static Attempt Awaiting(bool practice = false) => Attempt.Start(new AttemptStart(
        Guid.NewGuid(), Guid.NewGuid(), 1, Start, Start.AddMinutes(40), new string('a', 64),
        [new AttemptQuestionSeed(Guid.NewGuid(), null)], ExamSessionId: Guid.NewGuid(), AwaitingEntry: !practice,
        IsPractice: practice, TimeMultiplier: 1.5m));

    [Fact]
    public void Enter_HandsOverTheTokenOnce()
    {
        var attempt = Awaiting();
        attempt.AwaitingEntry.ShouldBeTrue();

        attempt.Enter(Start.AddSeconds(3), new string('b', 64));

        attempt.AwaitingEntry.ShouldBeFalse();
        attempt.ExamSessionTokenHash.ShouldBe(new string('b', 64));
        attempt.TimeMultiplier.ShouldBe(1.5m);
        Should.Throw<DomainException>(() => attempt.Enter(Start, new string('c', 64))).Code.ShouldBe(Attempt.InvalidTransitionCode);
    }

    [Fact]
    public void Watchdog_IgnoresAttemptsNotYetEnteredAndPractice()
    {
        var late = Start.AddHours(1);

        Awaiting().IsHeartbeatStale(late, TimeSpan.FromSeconds(30)).ShouldBeFalse();
        Awaiting(practice: true).IsHeartbeatStale(late, TimeSpan.FromSeconds(30)).ShouldBeFalse();

        var entered = Awaiting();
        entered.Enter(Start, new string('b', 64));
        entered.IsHeartbeatStale(late, TimeSpan.FromSeconds(30)).ShouldBeTrue();
    }

    [Fact]
    public void Enter_WorksWhileTheSessionIsPaused()
    {
        var attempt = Awaiting();
        attempt.Pause(Start.AddMinutes(1));

        attempt.Enter(Start.AddMinutes(2), new string('b', 64));

        attempt.Status.ShouldBe(AttemptStatus.Paused);
        attempt.AwaitingEntry.ShouldBeFalse();
    }
}
