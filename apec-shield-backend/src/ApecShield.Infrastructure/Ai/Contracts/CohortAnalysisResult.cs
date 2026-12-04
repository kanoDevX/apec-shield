namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Result of a cohort (collusion) analysis (spec §12.6).</summary>
internal sealed record CohortAnalysisResult(IReadOnlyList<CohortPair> Pairs, string Summary, string? SummarySource = null);
