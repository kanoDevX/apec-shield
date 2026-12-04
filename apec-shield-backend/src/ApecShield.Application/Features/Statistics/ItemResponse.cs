namespace ApecShield.Application.Features.Statistics;

/// <summary>One attempt's result on one question, input of <see cref="ItemAnalysis"/>.</summary>
/// <param name="AttemptId">The attempt (stable tie-break when ranking).</param>
/// <param name="TotalPercent">The attempt's total percent (ranks attempts into upper / lower groups).</param>
/// <param name="Score">Share of the question's points earned, 0–1.</param>
/// <param name="Answered">Whether the student answered.</param>
/// <param name="TimeMs">Server-measured time on the question; <c>null</c> when never viewed.</param>
public sealed record ItemResponse(Guid AttemptId, decimal TotalPercent, decimal Score, bool Answered, long? TimeMs);
