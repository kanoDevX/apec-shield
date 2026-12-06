namespace ApecShield.Application.Features.Ai;

/// <summary>
/// An AI-suggested essay grade (F24). Shown to staff only; the teacher confirms each grade
/// (<c>POST /essay-suggestions/{id}/accept</c>), so nothing is graded by the AI.
/// </summary>
public sealed record EssaySuggestionDto(Guid Id, Guid AttemptId, Guid QuestionId, decimal SuggestedPoints, decimal MaxPoints,
    string Justification, IReadOnlyList<RubricMatchDto> RubricMatches, IReadOnlyList<string> Flags, DateTimeOffset CreatedAt,
    DateTimeOffset? AcceptedAt, decimal? AcceptedPoints);
