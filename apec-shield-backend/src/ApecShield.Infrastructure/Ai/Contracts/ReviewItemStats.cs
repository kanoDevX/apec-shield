namespace ApecShield.Infrastructure.Ai.Contracts;

/// <summary>
/// Aggregated item statistics of one question (no student data): facility p, discrimination D, point-biserial, the
/// median time and how often each option (in display order) was chosen.
/// </summary>
internal sealed record ReviewItemStats(
    string QuestionRef,
    int Served,
    int Answered,
    decimal? Difficulty,
    decimal? Discrimination,
    decimal? PointBiserial,
    long? MedianTimeMs,
    IReadOnlyList<int>? OptionCounts);
