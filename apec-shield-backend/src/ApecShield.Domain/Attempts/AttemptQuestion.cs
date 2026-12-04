using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;

namespace ApecShield.Domain.Attempts;

/// <summary>Per-attempt question slot: order, answer and server-measured timing.</summary>
public sealed class AttemptQuestion
{
    private AttemptQuestion()
    {
    }

    internal AttemptQuestion(Guid questionId, int position, string? optionOrderJson, Guid? questionVersionId = null)
    {
        QuestionId = questionId;
        Position = position;
        OptionOrderJson = optionOrderJson;
        QuestionVersionId = questionVersionId;
    }

    public Guid AttemptId { get; private set; }

    public Guid QuestionId { get; private set; }

    /// <summary>1-based position in this attempt.</summary>
    public int Position { get; private set; }

    public string? OptionOrderJson { get; private set; }

    /// <summary>The bank version served (statistics per version across tests); <c>null</c> for test-only questions.</summary>
    public Guid? QuestionVersionId { get; private set; }

    public QuestionAnswer? Answer { get; private set; }

    public DateTimeOffset? AnsweredAt { get; private set; }

    public int AnswerChangeCount { get; private set; }

    public long TotalTimeMs { get; private set; }

    public int VisitCount { get; private set; }

    public DateTimeOffset? FirstViewedAt { get; private set; }

    public bool? IsCorrect { get; private set; }

    public decimal? PointsAwarded { get; private set; }

    public string? TeacherComment { get; private set; }

    /// <summary>A teacher set the points; automatic grading (also a regrade) leaves them alone.</summary>
    public bool ManuallyGraded { get; private set; }

    /// <summary>
    /// Stores an answer stamped with server time. <see cref="AnswerChangeCount"/> grows only when the
    /// answer actually differs from the previous one. Returns <c>true</c> when something changed.
    /// </summary>
    public bool SetAnswer(QuestionType questionType, QuestionAnswer answer, DateTimeOffset serverNow)
    {
        ArgumentNullException.ThrowIfNull(answer);
        Guard.That(answer.QuestionType == questionType, "ANSWER_TYPE_MISMATCH");
        var shapeError = answer.ValidateShape();
        Guard.That(shapeError is null, shapeError ?? string.Empty);

        if (Answer is not null
            && string.Equals(DomainJson.Serialize(Answer), DomainJson.Serialize(answer), StringComparison.Ordinal))
        {
            return false;
        }

        if (Answer is not null)
        {
            AnswerChangeCount++;
        }

        Answer = answer;
        AnsweredAt = serverNow;
        return true;
    }

    public void MarkViewed(DateTimeOffset serverNow)
    {
        FirstViewedAt ??= serverNow;
        VisitCount++;
    }

    public void AddTime(long durationMs)
    {
        Guard.That(durationMs >= 0, "VISIT_DURATION_INVALID");
        TotalTimeMs += durationMs;
    }

    public void ApplyAutoGrade(bool isCorrect, decimal points)
    {
        IsCorrect = isCorrect;
        PointsAwarded = points;
    }

    public void ApplyManualGrade(decimal points, decimal maxPoints, string? comment)
    {
        Guard.That(points >= 0 && points <= maxPoints, "GRADE_POINTS_INVALID");
        PointsAwarded = points;
        IsCorrect = points == maxPoints;
        ManuallyGraded = true;
        TeacherComment = Guard.Optional(comment, "GRADE_COMMENT_INVALID", DomainLimits.TeacherComment);
    }
}
