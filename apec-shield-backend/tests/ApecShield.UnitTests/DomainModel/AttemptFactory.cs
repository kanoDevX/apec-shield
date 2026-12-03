using ApecShield.Domain.Attempts;

namespace ApecShield.UnitTests.DomainModel;

/// <summary>Builds attempts in any status of the state machine through legal transitions only.</summary>
internal static class AttemptFactory
{
    public static readonly DateTimeOffset Start = new(2026, 9, 1, 9, 0, 0, TimeSpan.Zero);

    public static Attempt InProgress(int durationMinutes = 40) => Attempt.Start(new AttemptStart(
        TestId: Guid.NewGuid(),
        StudentId: Guid.NewGuid(),
        AttemptNumber: 1,
        Now: Start,
        DeadlineAt: Start.AddMinutes(durationMinutes),
        SessionTokenHash: new string('a', 64),
        Questions: [new AttemptQuestionSeed(Guid.NewGuid(), null), new AttemptQuestionSeed(Guid.NewGuid(), null)]));

    public static Attempt In(AttemptStatus status)
    {
        var attempt = InProgress();
        var at = Start.AddMinutes(10);
        switch (status)
        {
            case AttemptStatus.InProgress:
                break;
            case AttemptStatus.Paused:
                attempt.Pause(at);
                break;
            case AttemptStatus.Submitted:
                attempt.Submit(at);
                break;
            case AttemptStatus.AutoSubmittedTimeout:
                attempt.AutoSubmit(at);
                break;
            case AttemptStatus.TerminatedViolation:
                attempt.TerminateForViolation(at, nameof(ViolationType.TabHidden));
                break;
            case AttemptStatus.TerminatedConnectionLost:
                attempt.TerminateConnectionLost(at);
                break;
            case AttemptStatus.TerminatedByTeacher:
                attempt.ForceEnd(at);
                break;
            case AttemptStatus.ResumeAllowed:
                attempt.TerminateForViolation(at, nameof(ViolationType.FullscreenExit));
                attempt.AllowResume(5);
                break;
            case AttemptStatus.Voided:
                attempt.TerminateForViolation(at, nameof(ViolationType.PageUnload));
                attempt.Void();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(status), status, null);
        }

        attempt.Status.ShouldBe(status);
        return attempt;
    }
}
