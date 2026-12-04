namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>Timing statistics of the finished attempts of the same test (the comparison baseline).</summary>
internal sealed record CohortBaseline(int AttemptsCount, IReadOnlyList<CohortQuestionStats> PerQuestion);
