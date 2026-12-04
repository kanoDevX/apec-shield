using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using static ApecShield.Domain.Attempts.AttemptStatus;

namespace ApecShield.UnitTests.DomainModel;

/// <summary>Every operation × every status: legal transitions land in the expected status, all others throw.</summary>
public sealed class AttemptStateMachineTests
{
    private static readonly DateTimeOffset Later = AttemptFactory.Start.AddMinutes(20);

    /// <summary>Operation name → (statuses where it is legal, resulting status or null when unchanged).</summary>
    private static readonly Dictionary<string, (AttemptStatus[] From, AttemptStatus? To, Action<Attempt> Run)> Operations =
        new(StringComparer.Ordinal)
        {
            ["Submit"] = ([InProgress], Submitted, a => a.Submit(Later)),
            ["AutoSubmit"] = ([InProgress], AutoSubmittedTimeout, a => a.AutoSubmit(Later)),
            ["TerminateForViolation"] = ([InProgress], TerminatedViolation, a => a.TerminateForViolation(Later, "TabHidden")),
            ["TerminateConnectionLost"] = ([InProgress], TerminatedConnectionLost, a => a.TerminateConnectionLost(Later)),
            ["ForceEnd"] = ([InProgress, Paused, ResumeAllowed], TerminatedByTeacher, a => a.ForceEnd(Later)),
            ["Pause"] = ([InProgress], Paused, a => a.Pause(Later)),
            ["Unpause"] = ([Paused], InProgress, a => a.Unpause(Later)),
            ["AllowResume"] = ([TerminatedViolation, TerminatedConnectionLost, TerminatedByTeacher], ResumeAllowed,
                a => a.AllowResume(10)),
            ["Resume"] = ([ResumeAllowed], InProgress, a => a.Resume(Later, new string('b', 64))),
            ["Void"] = ([TerminatedViolation, TerminatedConnectionLost, TerminatedByTeacher, AutoSubmittedTimeout], Voided,
                a => a.Void()),
            ["AddTime"] = ([InProgress, Paused, ResumeAllowed], null, a => a.AddTime(5)),
            ["RecordWarning"] = ([InProgress], null, a => a.RecordWarning()),
            ["RecordHeartbeat"] = ([InProgress, Paused], null, a => a.RecordHeartbeat(Later)),
        };

    public static TheoryData<string, AttemptStatus> AllCombinations()
    {
        var data = new TheoryData<string, AttemptStatus>();
        foreach (var operation in Operations.Keys)
        {
            foreach (var status in Enum.GetValues<AttemptStatus>())
            {
                data.Add(operation, status);
            }
        }

        return data;
    }

    [Theory]
    [MemberData(nameof(AllCombinations))]
    public void Operation_IsAllowedOnlyFromLegalStatuses(string operation, AttemptStatus from)
    {
        var (legalFrom, to, run) = Operations[operation];
        var attempt = AttemptFactory.In(from);

        if (legalFrom.Contains(from))
        {
            run(attempt);
            attempt.Status.ShouldBe(to ?? from);
        }
        else
        {
            var ex = Should.Throw<DomainException>(() => run(attempt));
            ex.Code.ShouldBe(Attempt.InvalidTransitionCode);
            attempt.Status.ShouldBe(from);
        }
    }

    [Fact]
    public void TerminateForViolation_FlagsCheatingAndKeepsRemainingTime()
    {
        var attempt = AttemptFactory.InProgress(durationMinutes: 40);

        attempt.TerminateForViolation(AttemptFactory.Start.AddMinutes(15), "WindowBlur");

        attempt.CheatingSuspected.ShouldBeTrue();
        attempt.ViolationCount.ShouldBe(1);
        attempt.RemainingSecondsAtEnd.ShouldBe(25 * 60);
        attempt.EndedReason.ShouldBe("WindowBlur");
    }

    [Fact]
    public void ConnectionLost_IsNotFlaggedAsCheating()
    {
        var attempt = AttemptFactory.InProgress();

        attempt.TerminateConnectionLost(AttemptFactory.Start.AddMinutes(5));

        attempt.CheatingSuspected.ShouldBeFalse();
    }

    [Fact]
    public void Resume_SetsDeadlineFromRemainingTimePlusExtraMinutes_AndRotatesToken()
    {
        var attempt = AttemptFactory.InProgress(durationMinutes: 40);
        attempt.TerminateForViolation(AttemptFactory.Start.AddMinutes(30), "TabHidden"); // 10 min left
        attempt.AllowResume(extraMinutes: 5);
        var resumeAt = AttemptFactory.Start.AddHours(2);

        attempt.Resume(resumeAt, new string('c', 64));

        attempt.Status.ShouldBe(InProgress);
        attempt.DeadlineAt.ShouldBe(resumeAt.AddMinutes(15));
        attempt.ExamSessionTokenHash.ShouldBe(new string('c', 64));
        attempt.RestoreCount.ShouldBe(1);
        attempt.CheatingSuspected.ShouldBeTrue("the red badge survives a restore");
    }

    [Fact]
    public void Resume_WithoutTimeLeftAndWithoutExtraMinutes_GetsTheMinimum()
    {
        var attempt = AttemptFactory.InProgress(durationMinutes: 10);
        attempt.TerminateConnectionLost(AttemptFactory.Start.AddMinutes(11));
        attempt.AllowResume(0);
        var resumeAt = AttemptFactory.Start.AddHours(1);

        attempt.Resume(resumeAt, new string('c', 64));

        attempt.DeadlineAt.ShouldBe(resumeAt.AddSeconds(Attempt.MinResumeSeconds));
    }

    [Fact]
    public void AddTime_MovesRunningDeadline_AndKeepsMinutesForFrozenClocks()
    {
        var running = AttemptFactory.InProgress(durationMinutes: 40);
        var deadline = running.DeadlineAt;
        running.AddTime(10);
        running.DeadlineAt.ShouldBe(deadline.AddMinutes(10));

        var paused = AttemptFactory.InProgress(durationMinutes: 40);
        paused.Pause(AttemptFactory.Start.AddMinutes(10));
        paused.AddTime(5);
        paused.RemainingSeconds(AttemptFactory.Start.AddHours(5)).ShouldBe(35 * 60);

        Should.Throw<DomainException>(() => running.AddTime(0)).Code.ShouldBe("ADD_TIME_MINUTES_INVALID");
    }

    [Fact]
    public void Pause_FreezesTheClock()
    {
        var attempt = AttemptFactory.InProgress(durationMinutes: 40);
        attempt.Pause(AttemptFactory.Start.AddMinutes(10));

        var unpauseAt = AttemptFactory.Start.AddMinutes(25);
        attempt.Unpause(unpauseAt);

        attempt.DeadlineAt.ShouldBe(unpauseAt.AddMinutes(30));
    }

    [Fact]
    public void AutoSubmit_LeavesNoRemainingTime()
    {
        var attempt = AttemptFactory.InProgress();

        attempt.AutoSubmit(AttemptFactory.Start.AddMinutes(40));

        attempt.RemainingSecondsAtEnd.ShouldBe(0);
        attempt.SubmittedAt.ShouldNotBeNull();
    }

    [Fact]
    public void ApplyGrade_RequiresFinishedAttempt_AndComputesPercent()
    {
        var attempt = AttemptFactory.InProgress();
        Should.Throw<DomainException>(() => attempt.ApplyGrade(1, 2, pendingManual: false));

        attempt.Submit(Later);
        attempt.ApplyGrade(7, 8, pendingManual: true);

        attempt.Percent.ShouldBe(87.5m);
        attempt.GradingStatus.ShouldBe(GradingStatus.PendingManual);
    }

    [Fact]
    public void ActiveStatuses_MatchTheFilteredUniqueIndex()
    {
        AttemptStatusRules.Active.ShouldBe([InProgress, Paused, ResumeAllowed]);
    }

    [Fact]
    public void HeartbeatStaleness_IsDetected()
    {
        var attempt = AttemptFactory.InProgress();

        attempt.IsHeartbeatStale(AttemptFactory.Start.AddSeconds(15), TimeSpan.FromSeconds(20)).ShouldBeFalse();
        attempt.IsHeartbeatStale(AttemptFactory.Start.AddSeconds(21), TimeSpan.FromSeconds(20)).ShouldBeTrue();
    }
}
