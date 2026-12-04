using ApecShield.Domain.Common;
using ApecShield.Domain.Sessions;

namespace ApecShield.UnitTests.Sessions;

public sealed class ExamSessionTests
{
    private static readonly DateTimeOffset Now = new(2026, 9, 1, 9, 0, 0, TimeSpan.Zero);

    private static ExamSession NewSession(int cutoff = 10) =>
        ExamSession.Create(Guid.NewGuid(), Guid.NewGuid(), "Lab 2", cutoff, LateJoinTimeMode.FromSessionStart, [1, 2, 3]);

    [Fact]
    public void Lifecycle_LobbyRunningPausedClosed()
    {
        var session = NewSession();
        session.AcceptsJoins(Now).ShouldBeTrue();

        session.Start(Now);
        session.Status.ShouldBe(ExamSessionStatus.Running);
        session.StartedAt.ShouldBe(Now);

        session.Pause(Now.AddMinutes(5));
        session.IsPaused.ShouldBeTrue();
        Should.Throw<DomainException>(() => session.Close(Now)).Code.ShouldBe(ExamSession.NotInStatusCode);

        session.Resume();
        session.Close(Now.AddMinutes(20));
        session.Status.ShouldBe(ExamSessionStatus.Closed);
        session.AcceptsJoins(Now.AddMinutes(1)).ShouldBeFalse();
    }

    [Fact]
    public void LateJoin_AllowedUntilTheCutoff()
    {
        var session = NewSession(cutoff: 10);
        session.Start(Now);

        session.AcceptsJoins(Now.AddMinutes(10)).ShouldBeTrue();
        session.AcceptsJoins(Now.AddMinutes(10).AddSeconds(1)).ShouldBeFalse();
    }

    [Fact]
    public void InvalidTransitions_AreConflicts()
    {
        var session = NewSession();

        Should.Throw<DomainException>(() => session.Pause(Now)).Kind.ShouldBe(DomainErrorKind.Conflict);
        session.Start(Now);
        Should.Throw<DomainException>(() => session.Start(Now)).Code.ShouldBe(ExamSession.NotInStatusCode);
        Should.Throw<DomainException>(session.Resume).Code.ShouldBe(ExamSession.NotInStatusCode);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(61)]
    public void Cutoff_OutOfRange_IsRejected(int minutes) =>
        Should.Throw<DomainException>(() => NewSession(minutes)).Code.ShouldBe("SESSION_LATE_JOIN_CUTOFF_INVALID");

    [Fact]
    public void Kick_OnlyBeforeTheAttemptStarted()
    {
        var session = NewSession();
        var waiting = ExamSessionParticipant.Join(session, Guid.NewGuid(), Now);
        var started = ExamSessionParticipant.Join(session, Guid.NewGuid(), Now);
        started.LinkAttempt(Guid.NewGuid());

        waiting.Kick(Now);
        waiting.IsKicked.ShouldBeTrue();
        Should.Throw<DomainException>(() => started.Kick(Now)).Code.ShouldBe("SESSION_PARTICIPANT_STARTED");
    }
}
