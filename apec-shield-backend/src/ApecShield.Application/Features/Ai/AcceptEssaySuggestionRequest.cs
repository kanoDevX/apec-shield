namespace ApecShield.Application.Features.Ai;

/// <summary>Confirm a suggestion: <see cref="Points"/> overrides the suggested points; <see cref="Comment"/> is the teacher's own.</summary>
public sealed record AcceptEssaySuggestionRequest(decimal? Points = null, string? Comment = null);
