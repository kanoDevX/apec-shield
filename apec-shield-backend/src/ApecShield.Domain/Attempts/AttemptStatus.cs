namespace ApecShield.Domain.Attempts;

/// <summary>Attempt lifecycle (PROJECT_SPEC §6.4).</summary>
public enum AttemptStatus
{
    InProgress = 0,
    Paused = 1,
    Submitted = 2,
    AutoSubmittedTimeout = 3,
    TerminatedViolation = 4,
    TerminatedConnectionLost = 5,
    TerminatedByTeacher = 6,
    ResumeAllowed = 7,
    Voided = 8,
}
