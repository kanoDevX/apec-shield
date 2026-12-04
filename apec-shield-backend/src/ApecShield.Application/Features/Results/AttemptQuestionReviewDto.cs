using ApecShield.Application.Features.Questions;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Application.Features.Results;

/// <summary>
/// A question of an attempt as the teacher reviews it: the answer given, the key, points and timing. A calculated
/// question's text shows the attempt's values; <c>Variables</c> and <c>ExpectedValue</c> are what this attempt was graded on.
/// </summary>
public sealed record AttemptQuestionReviewDto(
    int Position,
    Guid QuestionId,
    QuestionType Type,
    string Text,
    decimal MaxPoints,
    decimal? PointsAwarded,
    bool? IsCorrect,
    bool NeedsManualGrading,
    bool ManuallyGraded,
    QuestionAnswer? Answer,
    AnswerKey? AnswerKey,
    IReadOnlyList<TeacherOptionDto> Options,
    long TotalTimeMs,
    int VisitCount,
    int AnswerChangeCount,
    DateTimeOffset? FirstViewedAt,
    DateTimeOffset? AnsweredAt,
    string? TeacherComment,
    IReadOnlyDictionary<string, decimal>? Variables = null,
    double? ExpectedValue = null);
