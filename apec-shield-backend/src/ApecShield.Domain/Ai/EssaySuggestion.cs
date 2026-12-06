using ApecShield.Domain.Common;

namespace ApecShield.Domain.Ai;

/// <summary>
/// An AI-suggested grade for one essay answer (F24). Only a suggestion: nothing is graded until a teacher accepts it
/// (optionally with other points), which then goes through the normal manual grading.
/// </summary>
public sealed class EssaySuggestion : Entity
{
    private EssaySuggestion()
    {
        Justification = string.Empty;
        RubricMatchesJson = "[]";
    }

    public Guid TestId { get; private set; }

    public Guid AttemptId { get; private set; }

    public Guid QuestionId { get; private set; }

    public decimal SuggestedPoints { get; private set; }

    public decimal MaxPoints { get; private set; }

    public string Justification { get; private set; }

    /// <summary><c>[{criterion, points, evidenceQuote}]</c>.</summary>
    public string RubricMatchesJson { get; private set; }

    /// <summary>Flags raised by the AI service, e.g. <c>LOW_AGREEMENT</c>, <c>INJECTION_ATTEMPT</c>.</summary>
    public string? FlagsJson { get; private set; }

    public Guid SourceJobId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? AcceptedAt { get; private set; }

    public Guid? AcceptedBy { get; private set; }

    /// <summary>The points the teacher confirmed (may differ from the suggestion).</summary>
    public decimal? AcceptedPoints { get; private set; }

    public bool IsAccepted => AcceptedAt is not null;

    public static EssaySuggestion Create(Guid testId, Guid attemptId, Guid questionId, decimal suggestedPoints, decimal maxPoints,
        string justification, string rubricMatchesJson, string? flagsJson, Guid sourceJobId, DateTimeOffset now)
    {
        Guard.That(maxPoints > 0 && suggestedPoints >= 0 && suggestedPoints <= maxPoints, "ESSAY_SUGGESTION_POINTS_INVALID");
        return new EssaySuggestion
        {
            TestId = Guard.NotEmpty(testId, "TEST_ID_REQUIRED"),
            AttemptId = Guard.NotEmpty(attemptId, "ATTEMPT_ID_REQUIRED"),
            QuestionId = Guard.NotEmpty(questionId, "QUESTION_ID_REQUIRED"),
            SuggestedPoints = suggestedPoints,
            MaxPoints = maxPoints,
            Justification = Guard.NotBlank(justification, "ESSAY_SUGGESTION_JUSTIFICATION_INVALID", DomainLimits.Description),
            RubricMatchesJson = Guard.NotBlank(rubricMatchesJson, "ESSAY_SUGGESTION_RUBRIC_INVALID", DomainLimits.AiResultJson),
            FlagsJson = Guard.Optional(flagsJson, "ESSAY_SUGGESTION_FLAGS_INVALID", DomainLimits.SmallJson),
            SourceJobId = Guard.NotEmpty(sourceJobId, "AI_JOB_ID_REQUIRED"),
            CreatedAt = now,
        };
    }

    /// <summary>The teacher confirms the grade; once only.</summary>
    public void Accept(decimal points, Guid teacherId, DateTimeOffset now)
    {
        Guard.That(!IsAccepted, "ESSAY_SUGGESTION_ALREADY_ACCEPTED", "The suggestion has already been accepted.",
            DomainErrorKind.Conflict);
        Guard.That(points >= 0 && points <= MaxPoints, "ESSAY_SUGGESTION_POINTS_INVALID");
        AcceptedPoints = points;
        AcceptedBy = Guard.NotEmpty(teacherId, "TEACHER_ID_REQUIRED");
        AcceptedAt = now;
    }
}
