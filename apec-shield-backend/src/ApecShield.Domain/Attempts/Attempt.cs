using ApecShield.Domain.Common;

namespace ApecShield.Domain.Attempts;

/// <summary>
/// One student's attempt at a test. All transitions of the state machine in PROJECT_SPEC §6.4 are
/// explicit methods; an illegal transition throws <see cref="DomainException"/> with code
/// <c>ATTEMPT_INVALID_TRANSITION</c>.
/// </summary>
public sealed class Attempt : Entity, IAuditable
{
    public const string InvalidTransitionCode = "ATTEMPT_INVALID_TRANSITION";

    /// <summary>A resumed attempt always gets at least this much time.</summary>
    public const int MinResumeSeconds = 60;

    /// <summary>Upper bound for extra minutes in one teacher action.</summary>
    public const int MaxExtraMinutes = 240;

    private readonly List<AttemptQuestion> _questions = [];

    private Attempt()
    {
        ExamSessionTokenHash = string.Empty;
    }

    public Guid TestId { get; private set; }

    public Guid StudentId { get; private set; }

    public int AttemptNumber { get; private set; }

    public AttemptStatus Status { get; private set; }

    public DateTimeOffset StartedAt { get; private set; }

    public DateTimeOffset DeadlineAt { get; private set; }

    public DateTimeOffset? SubmittedAt { get; private set; }

    /// <summary>When the attempt left <see cref="AttemptStatus.InProgress"/> for a final or terminated status.</summary>
    public DateTimeOffset? EndedAt { get; private set; }

    /// <summary>Machine-readable reason, e.g. the violation type that terminated the attempt.</summary>
    public string? EndedReason { get; private set; }

    [PersonalData(Purpose = "Assessment result", Retention = "official record of the college: not deleted automatically")]
    public decimal? Score { get; private set; }

    public decimal? MaxScore { get; private set; }

    public decimal? Percent { get; private set; }

    public GradingStatus GradingStatus { get; private set; }

    public string ExamSessionTokenHash { get; private set; }

    [PersonalData(Purpose = "Exam integrity: keyed hash of the address the attempt started from", Retention = "Retention.ExamEvidenceYears (default 3 years)")]
    public string? StartIpHash { get; private set; }

    [PersonalData(Purpose = "Exam integrity: shortened browser description", Retention = "Retention.ExamEvidenceYears (default 3 years)")]
    public string? StartUserAgent { get; private set; }

    public DateTimeOffset? LastHeartbeatAt { get; private set; }

    public int ViolationCount { get; private set; }

    public int WarningCount { get; private set; }

    /// <summary>Seconds left on the clock when the attempt stopped (termination or pause).</summary>
    public int? RemainingSecondsAtEnd { get; private set; }

    /// <summary>Extra minutes granted by the last restore, applied when the student resumes.</summary>
    public int PendingExtraMinutes { get; private set; }

    public int RestoreCount { get; private set; }

    /// <summary>Set when a terminating violation ended the attempt; survives later restores (red badge).</summary>
    public bool CheatingSuspected { get; private set; }

    /// <summary>An attempt at a Practice test (F10): no violations, never graded into statistics or the gradebook.</summary>
    public bool IsPractice { get; private set; }

    /// <summary>The classroom session the attempt was started through (F07).</summary>
    public Guid? ExamSessionId { get; private set; }

    /// <summary>
    /// Created by "Start for everyone" and not yet opened by the student: no session token was handed out yet, so the
    /// heartbeat watchdog leaves it alone until <see cref="Enter"/>.
    /// </summary>
    public bool AwaitingEntry { get; private set; }

    /// <summary>Accommodation applied at start (1 = none), for results and exports (F09).</summary>
    public decimal TimeMultiplier { get; private set; } = 1m;

    public int AccommodationMinutes { get; private set; }

    /// <summary>A teacher's override changed this student's window, duration or attempts.</summary>
    public bool HasOverride { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyList<AttemptQuestion> Questions => _questions.AsReadOnly();

    public static Attempt Start(AttemptStart start)
    {
        ArgumentNullException.ThrowIfNull(start);
        Guard.That(start.AttemptNumber >= 1, "ATTEMPT_NUMBER_INVALID");
        Guard.That(start.DeadlineAt > start.Now, "ATTEMPT_DEADLINE_INVALID");
        Guard.That(start.Questions.Count > 0, "ATTEMPT_HAS_NO_QUESTIONS");

        var attempt = new Attempt
        {
            TestId = Guard.NotEmpty(start.TestId, "TEST_ID_REQUIRED"),
            StudentId = Guard.NotEmpty(start.StudentId, "STUDENT_ID_REQUIRED"),
            AttemptNumber = start.AttemptNumber,
            Status = AttemptStatus.InProgress,
            StartedAt = start.Now,
            DeadlineAt = start.DeadlineAt,
            LastHeartbeatAt = start.Now,
            ExamSessionTokenHash = Guard.NotBlank(start.SessionTokenHash, "ATTEMPT_TOKEN_REQUIRED", DomainLimits.HashHex),
            StartIpHash = Guard.Optional(start.IpHash, "ATTEMPT_IP_HASH_INVALID", DomainLimits.HashHex),
            StartUserAgent = Truncate(start.UserAgent, DomainLimits.UserAgent),
            GradingStatus = GradingStatus.NotGraded,
            IsPractice = start.IsPractice,
            ExamSessionId = start.ExamSessionId,
            AwaitingEntry = start.AwaitingEntry,
            TimeMultiplier = start.TimeMultiplier,
            AccommodationMinutes = start.AccommodationMinutes,
            HasOverride = start.HasOverride,
        };

        for (var i = 0; i < start.Questions.Count; i++)
        {
            var q = start.Questions[i];
            attempt._questions.Add(new AttemptQuestion(q.QuestionId, i + 1, q.OptionOrderJson, q.QuestionVersionId)
            {
                VariablesJson = q.VariablesJson,
                ExpectedValue = q.ExpectedValue,
            });
        }

        return attempt;
    }

    // ----------------------------------------------------------------------------------------
    // Transitions out of InProgress
    // ----------------------------------------------------------------------------------------

    public void Submit(DateTimeOffset now)
    {
        EnsureStatus(AttemptStatus.InProgress);
        Finish(AttemptStatus.Submitted, now, reason: null);
        SubmittedAt = now;
    }

    public void AutoSubmit(DateTimeOffset now)
    {
        EnsureStatus(AttemptStatus.InProgress);
        Finish(AttemptStatus.AutoSubmittedTimeout, now, "Timeout");
        SubmittedAt = now;
        RemainingSecondsAtEnd = 0;
    }

    public void TerminateForViolation(DateTimeOffset now, string violationType)
    {
        EnsureStatus(AttemptStatus.InProgress);
        ViolationCount++;
        CheatingSuspected = true;
        Finish(AttemptStatus.TerminatedViolation, now, violationType);
    }

    public void TerminateConnectionLost(DateTimeOffset now)
    {
        EnsureStatus(AttemptStatus.InProgress);
        Finish(AttemptStatus.TerminatedConnectionLost, now, "HeartbeatLost");
    }

    /// <summary>Teacher ends the attempt. Allowed while in progress, paused or waiting for resume.</summary>
    public void ForceEnd(DateTimeOffset now)
    {
        EnsureStatus(AttemptStatus.InProgress, AttemptStatus.Paused, AttemptStatus.ResumeAllowed);
        if (Status == AttemptStatus.InProgress)
        {
            RemainingSecondsAtEnd = SecondsLeft(now);
        }

        Status = AttemptStatus.TerminatedByTeacher;
        EndedAt = now;
        EndedReason = "ForceEnd";
        PendingExtraMinutes = 0;
    }

    /// <summary>Records a non-terminating violation in WarnThenTerminate mode.</summary>
    public void RecordWarning()
    {
        EnsureStatus(AttemptStatus.InProgress);
        WarningCount++;
        ViolationCount++;
    }

    /// <summary>
    /// The student opens an attempt that "Start for everyone" created: the session token is issued now. Only once;
    /// a second device asking for it is a second session.
    /// </summary>
    public void Enter(DateTimeOffset now, string sessionTokenHash)
    {
        EnsureStatus(AttemptStatus.InProgress, AttemptStatus.Paused);
        Guard.That(AwaitingEntry, InvalidTransitionCode, "The attempt was already opened.", DomainErrorKind.Conflict);
        ExamSessionTokenHash = Guard.NotBlank(sessionTokenHash, "ATTEMPT_TOKEN_REQUIRED", DomainLimits.HashHex);
        AwaitingEntry = false;
        LastHeartbeatAt = now;
    }

    public void RecordHeartbeat(DateTimeOffset now)
    {
        EnsureStatus(AttemptStatus.InProgress, AttemptStatus.Paused);
        LastHeartbeatAt = now;
    }

    // ----------------------------------------------------------------------------------------
    // Pause (Phase 2, F07): timer frozen, no violations while paused
    // ----------------------------------------------------------------------------------------

    public void Pause(DateTimeOffset now)
    {
        EnsureStatus(AttemptStatus.InProgress);
        RemainingSecondsAtEnd = SecondsLeft(now);
        Status = AttemptStatus.Paused;
    }

    public void Unpause(DateTimeOffset now)
    {
        EnsureStatus(AttemptStatus.Paused);
        DeadlineAt = now.AddSeconds(RemainingSecondsAtEnd ?? 0);
        RemainingSecondsAtEnd = null;
        LastHeartbeatAt = now;
        Status = AttemptStatus.InProgress;
    }

    // ----------------------------------------------------------------------------------------
    // Restore flow
    // ----------------------------------------------------------------------------------------

    /// <summary>Teacher restore (ResumeSameAttempt): a terminated attempt may be re-entered by the student.</summary>
    public void AllowResume(int extraMinutes)
    {
        EnsureTerminated();
        Guard.That(extraMinutes is >= 0 and <= MaxExtraMinutes, "RESTORE_EXTRA_MINUTES_INVALID");
        PendingExtraMinutes = extraMinutes;
        RestoreCount++;
        Status = AttemptStatus.ResumeAllowed;
    }

    /// <summary>
    /// The student re-enters a restored attempt with a new exam session token. The clock gets the time that
    /// was left plus the granted extra minutes (at least <see cref="MinResumeSeconds"/>); the test window
    /// end is deliberately ignored.
    /// </summary>
    public void Resume(DateTimeOffset now, string newSessionTokenHash)
    {
        EnsureStatus(AttemptStatus.ResumeAllowed);
        ExamSessionTokenHash = Guard.NotBlank(newSessionTokenHash, "ATTEMPT_TOKEN_REQUIRED", DomainLimits.HashHex);
        DeadlineAt = now.AddSeconds(Math.Max(MinResumeSeconds, (RemainingSecondsAtEnd ?? 0) + (PendingExtraMinutes * 60)));
        RemainingSecondsAtEnd = null;
        PendingExtraMinutes = 0;
        EndedAt = null;
        EndedReason = null;
        LastHeartbeatAt = now;
        Status = AttemptStatus.InProgress;
    }

    /// <summary>
    /// Teacher restore (GrantNewAttempt): the terminated or timed-out attempt no longer counts. Its answers,
    /// timings and violations are kept for the record.
    /// </summary>
    public void Void()
    {
        if (!Status.IsTerminated() && Status != AttemptStatus.AutoSubmittedTimeout)
        {
            throw new DomainException(InvalidTransitionCode, $"Only a terminated or timed-out attempt can be voided (is {Status}).");
        }

        RestoreCount++;
        Status = AttemptStatus.Voided;
    }

    /// <summary>
    /// Teacher adds time to an attempt that has not finished: a running clock moves its deadline, a frozen
    /// one (paused or waiting for resume) keeps the minutes for later.
    /// </summary>
    public void AddTime(int minutes)
    {
        Guard.That(minutes is >= 1 and <= MaxExtraMinutes, "ADD_TIME_MINUTES_INVALID");
        switch (Status)
        {
            case AttemptStatus.InProgress:
                DeadlineAt = DeadlineAt.AddMinutes(minutes);
                break;
            case AttemptStatus.Paused:
                RemainingSecondsAtEnd = (RemainingSecondsAtEnd ?? 0) + (minutes * 60);
                break;
            case AttemptStatus.ResumeAllowed:
                PendingExtraMinutes = Math.Min(MaxExtraMinutes, PendingExtraMinutes + minutes);
                break;
            default:
                throw new DomainException(InvalidTransitionCode, $"Time can be added only to an active attempt (is {Status}).");
        }
    }

    /// <summary>Seconds the student would have on the clock right now (0 when finished).</summary>
    public int RemainingSeconds(DateTimeOffset now) => Status switch
    {
        AttemptStatus.InProgress => SecondsLeft(now),
        AttemptStatus.Paused => RemainingSecondsAtEnd ?? 0,
        AttemptStatus.ResumeAllowed => Math.Max(MinResumeSeconds, (RemainingSecondsAtEnd ?? 0) + (PendingExtraMinutes * 60)),
        _ => 0,
    };

    // ----------------------------------------------------------------------------------------
    // Grading
    // ----------------------------------------------------------------------------------------

    public void ApplyGrade(decimal score, decimal maxScore, bool pendingManual)
    {
        Guard.That(Status.IsFinished(), "ATTEMPT_NOT_FINISHED", kind: DomainErrorKind.Conflict);
        Guard.That(maxScore >= 0 && score >= 0 && score <= maxScore, "ATTEMPT_SCORE_INVALID");
        Score = score;
        MaxScore = maxScore;
        Percent = maxScore == 0 ? 0 : Math.Round(score / maxScore * 100, 2, MidpointRounding.AwayFromZero);
        GradingStatus = pendingManual ? GradingStatus.PendingManual : GradingStatus.Auto;
    }

    public void MarkManuallyGraded() => GradingStatus = GradingStatus.Graded;

    public bool IsPastDeadline(DateTimeOffset now, TimeSpan grace) => now > DeadlineAt + grace;

    /// <summary>Practice attempts and attempts nobody opened yet are never ended for a lost connection.</summary>
    public bool IsHeartbeatStale(DateTimeOffset now, TimeSpan timeout) =>
        Status == AttemptStatus.InProgress && !IsPractice && !AwaitingEntry && LastHeartbeatAt is { } last && now - last > timeout;

    public AttemptQuestion QuestionAt(int position) =>
        _questions.Find(q => q.Position == position)
        ?? throw new DomainException("ATTEMPT_POSITION_INVALID", "No question at this position.", DomainErrorKind.Validation);

    private int SecondsLeft(DateTimeOffset now) => Math.Max(0, (int)Math.Ceiling((DeadlineAt - now).TotalSeconds));

    private void Finish(AttemptStatus status, DateTimeOffset now, string? reason)
    {
        RemainingSecondsAtEnd = SecondsLeft(now);
        Status = status;
        EndedAt = now;
        EndedReason = Truncate(reason, DomainLimits.EndedReason);
    }

    private void EnsureStatus(params AttemptStatus[] allowed)
    {
        if (!allowed.Contains(Status))
        {
            throw new DomainException(InvalidTransitionCode, $"Not allowed while the attempt is {Status}.");
        }
    }

    private void EnsureTerminated()
    {
        if (!Status.IsTerminated())
        {
            throw new DomainException(InvalidTransitionCode, $"Only a terminated attempt can be restored (is {Status}).");
        }
    }

    private static string? Truncate(string? value, int max)
    {
        if (value is null || value.Length <= max)
        {
            return value;
        }

        return value[..max];
    }
}
