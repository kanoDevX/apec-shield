namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>One finished attempt; times are ms after the test epoch (the earliest start in the cohort).</summary>
internal sealed record CohortAttempt(string AttemptRef, long StartedAtEpochMs, IReadOnlyList<CohortAnswer> Answers);
