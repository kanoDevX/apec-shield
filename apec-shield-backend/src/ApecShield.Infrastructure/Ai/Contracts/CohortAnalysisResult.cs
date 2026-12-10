namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Result of a cohort (collusion) analysis.</summary>
internal sealed record CohortAnalysisResult(IReadOnlyList<CohortPair> Pairs, string Summary, string? SummarySource = null);
