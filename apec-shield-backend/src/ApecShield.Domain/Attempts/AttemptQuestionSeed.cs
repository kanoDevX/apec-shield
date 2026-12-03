namespace ApecShield.Domain.Attempts;

/// <summary>A question selected for an attempt, with its per-attempt option order (JSON array of ids).</summary>
public sealed record AttemptQuestionSeed(Guid QuestionId, string? OptionOrderJson);
