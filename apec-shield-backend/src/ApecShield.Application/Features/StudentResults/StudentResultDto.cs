using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.StudentResults;

/// <summary>
/// The student's result of one attempt, shaped by the test's <see cref="ResultVisibility"/>:
/// <c>Hidden</c> → status only; <c>ScoreOnly</c> → score, percent, passed; <c>ScoreAndReview</c> → also
/// <c>Review</c>, but only once no classmate can still be writing (<c>ReviewAvailable</c>).
/// <c>MessageCode</c> explains a terminated attempt (clients translate it). Scores stay hidden while
/// answers wait for manual grading (<c>GradingPending</c>). <c>AppealClosesAt</c> is set while the review is shown and
/// the test allows appeals (F13): the last moment a question can still be appealed.
/// </summary>
public sealed record StudentResultDto(
    Guid AttemptId,
    Guid TestId,
    string TestTitle,
    int AttemptNumber,
    AttemptStatus Status,
    ResultVisibility Visibility,
    DateTimeOffset? EndedAt,
    string? MessageCode,
    bool GradingPending,
    decimal? Score,
    decimal? MaxScore,
    decimal? Percent,
    bool? Passed,
    bool ReviewAvailable,
    IReadOnlyList<ReviewQuestionDto>? Review,
    DateTimeOffset? AppealClosesAt = null);
