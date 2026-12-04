namespace ApecShield.Application.Features.Statistics;

/// <summary>Result of <see cref="ItemAnalysis.Analyse"/>.</summary>
public sealed record ItemMetrics(
    decimal? Difficulty,
    decimal? Discrimination,
    decimal? PointBiserial,
    long? AverageTimeMs,
    long? MedianTimeMs,
    IReadOnlyList<string> ReviewReasons);
