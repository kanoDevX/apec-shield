namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Points given for one rubric criterion and a short quote of the essay supporting them.</summary>
internal sealed record RubricMatch(string Criterion, decimal Points, string? EvidenceQuote = null);
