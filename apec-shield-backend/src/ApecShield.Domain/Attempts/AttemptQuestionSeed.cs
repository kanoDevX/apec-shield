namespace ApecShield.Domain.Attempts;

/// <summary>
/// A question selected for an attempt, with its per-attempt option order (JSON array of ids) and, for a
/// question copied from the bank, the immutable bank version it equals.
/// </summary>
public sealed record AttemptQuestionSeed(Guid QuestionId, string? OptionOrderJson, Guid? QuestionVersionId = null);
