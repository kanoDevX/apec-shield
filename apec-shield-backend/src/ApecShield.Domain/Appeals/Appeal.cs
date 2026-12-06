using ApecShield.Domain.Common;

namespace ApecShield.Domain.Appeals;

/// <summary>A student's dispute of the grade of one question of an attempt (F13).</summary>
public sealed class Appeal : Entity, IAuditable
{
    public const int MinTextLength = 20;
    public const string AlreadyResolvedCode = "APPEAL_ALREADY_RESOLVED";

    private Appeal()
    {
        Text = string.Empty;
    }

    public Guid AttemptId { get; private set; }

    public Guid TestId { get; private set; }

    public Guid QuestionId { get; private set; }

    public Guid StudentId { get; private set; }

    [PersonalData(Purpose = "Appeal against a result", Retention = "official record of the college: not deleted automatically")]
    public string Text { get; private set; }

    public AppealStatus Status { get; private set; }

    public string? Reply { get; private set; }

    public Guid? ResolvedBy { get; private set; }

    public DateTimeOffset? ResolvedAt { get; private set; }

    public decimal? PointsBefore { get; private set; }

    public decimal? PointsAfter { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public byte[] RowVersion { get; private set; } = [];

    public static Appeal Create(Guid attemptId, Guid testId, Guid questionId, Guid studentId, string text)
    {
        var trimmed = Guard.NotBlank(text, "APPEAL_TEXT_INVALID", DomainLimits.AppealText);
        Guard.That(trimmed.Length >= MinTextLength, "APPEAL_TEXT_INVALID", $"An appeal needs at least {MinTextLength} characters.");
        return new Appeal
        {
            AttemptId = Guard.NotEmpty(attemptId, "APPEAL_ATTEMPT_REQUIRED"),
            TestId = Guard.NotEmpty(testId, "APPEAL_TEST_REQUIRED"),
            QuestionId = Guard.NotEmpty(questionId, "APPEAL_QUESTION_REQUIRED"),
            StudentId = Guard.NotEmpty(studentId, "STUDENT_ID_REQUIRED"),
            Text = trimmed,
            Status = AppealStatus.Open,
        };
    }

    /// <summary>Accepts or rejects. <paramref name="pointsAfter"/> is set when an accepted appeal changed the points.</summary>
    public void Resolve(bool accept, string? reply, Guid by, DateTimeOffset now, decimal? pointsBefore, decimal? pointsAfter)
    {
        Guard.That(Status == AppealStatus.Open, AlreadyResolvedCode, "The appeal is already resolved.", DomainErrorKind.Conflict);
        Guard.That(accept || pointsAfter is null, "APPEAL_REGRADE_ON_REJECT", "A rejected appeal cannot change points.");
        Status = accept ? AppealStatus.Accepted : AppealStatus.Rejected;
        Reply = Guard.Optional(reply, "APPEAL_REPLY_INVALID", DomainLimits.AppealText);
        Guard.That(accept || Reply is not null, "APPEAL_REPLY_REQUIRED", "A rejection needs a reply.");
        ResolvedBy = Guard.NotEmpty(by, "APPEAL_ACTOR_REQUIRED");
        ResolvedAt = now;
        PointsBefore = pointsBefore;
        PointsAfter = pointsAfter;
    }
}
