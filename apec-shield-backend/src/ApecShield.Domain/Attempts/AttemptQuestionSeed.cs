namespace ApecShield.Domain.Attempts;

/// <summary>
/// A question selected for an attempt, with its per-attempt option order (JSON array of ids) and, for a
/// question copied from the bank, the immutable bank version it equals. A calculated question also carries its drawn
/// values (<c>{"rho":1.25,"h":2350}</c>) and the expected answer computed from them.
/// </summary>
public sealed record AttemptQuestionSeed(
    Guid QuestionId,
    string? OptionOrderJson,
    Guid? QuestionVersionId = null,
    string? VariablesJson = null,
    double? ExpectedValue = null);
