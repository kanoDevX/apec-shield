namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Result of a quality review.</summary>
internal sealed record QualityReviewResult(IReadOnlyList<QualityIssue> Issues, string Summary);
