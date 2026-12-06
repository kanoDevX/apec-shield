namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>A suggested grade for one essay.</summary>
internal sealed record EssayAssessment(
    string EssayRef,
    decimal Points,
    string Justification,
    IReadOnlyList<RubricMatch>? RubricMatches = null,
    IReadOnlyList<string>? Flags = null);
