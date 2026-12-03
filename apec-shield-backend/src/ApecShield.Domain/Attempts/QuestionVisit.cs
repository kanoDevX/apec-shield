using ApecShield.Domain.Common;

namespace ApecShield.Domain.Attempts;

/// <summary>One server-timed visit of a question: the source of truth for answer timing.</summary>
public sealed class QuestionVisit : Entity
{
    private QuestionVisit()
    {
    }

    public Guid AttemptId { get; private set; }

    public Guid QuestionId { get; private set; }

    public DateTimeOffset EnteredAt { get; private set; }

    public DateTimeOffset? LeftAt { get; private set; }

    public long? DurationMs { get; private set; }

    public bool IsOpen => LeftAt is null;

    public static QuestionVisit Enter(Guid attemptId, Guid questionId, DateTimeOffset serverNow) => new()
    {
        AttemptId = Guard.NotEmpty(attemptId, "ATTEMPT_ID_REQUIRED"),
        QuestionId = Guard.NotEmpty(questionId, "QUESTION_ID_REQUIRED"),
        EnteredAt = serverNow,
    };

    /// <summary>Closes the visit and returns its duration in milliseconds.</summary>
    public long Leave(DateTimeOffset serverNow)
    {
        Guard.That(IsOpen, "VISIT_ALREADY_CLOSED", kind: DomainErrorKind.Conflict);
        var left = serverNow < EnteredAt ? EnteredAt : serverNow;
        LeftAt = left;
        DurationMs = (long)(left - EnteredAt).TotalMilliseconds;
        return DurationMs.Value;
    }
}
