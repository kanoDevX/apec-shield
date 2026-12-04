namespace ApecShield.Application.Features.Statistics;

/// <summary>Descriptive statistics of attempt percentages (population standard deviation). Empty input → nulls.</summary>
public sealed record ScoreSummaryDto(
    int Count,
    decimal? Mean,
    decimal? Median,
    decimal? StdDev,
    decimal? Min,
    decimal? Max,
    decimal? PassRate);
