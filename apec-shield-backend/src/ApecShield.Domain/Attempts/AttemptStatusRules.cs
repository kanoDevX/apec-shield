namespace ApecShield.Domain.Attempts;

public static class AttemptStatusRules
{
    /// <summary>Statuses covered by the filtered unique index "one active attempt per student and test".</summary>
    public static readonly IReadOnlyList<AttemptStatus> Active =
        [AttemptStatus.InProgress, AttemptStatus.Paused, AttemptStatus.ResumeAllowed];

    /// <summary>Statuses of attempts that count towards the result (see <see cref="IsFinished"/>).</summary>
    public static readonly IReadOnlyList<AttemptStatus> Finished =
    [
        AttemptStatus.Submitted, AttemptStatus.AutoSubmittedTimeout, AttemptStatus.TerminatedViolation,
        AttemptStatus.TerminatedConnectionLost, AttemptStatus.TerminatedByTeacher,
    ];

    public static bool IsActive(this AttemptStatus status) => Active.Contains(status);

    public static bool IsTerminated(this AttemptStatus status) =>
        status is AttemptStatus.TerminatedViolation or AttemptStatus.TerminatedConnectionLost
            or AttemptStatus.TerminatedByTeacher;

    /// <summary>Finished attempts that count towards the result (everything except active and voided).</summary>
    public static bool IsFinished(this AttemptStatus status) =>
        status is AttemptStatus.Submitted or AttemptStatus.AutoSubmittedTimeout || status.IsTerminated();
}
