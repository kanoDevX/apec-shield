using ApecShield.Domain.Tests;

namespace ApecShield.Application.Features.Statistics;

/// <summary>One test in the module summary.</summary>
public sealed record ModuleTestStatisticsDto(
    Guid TestId,
    string Title,
    TestStatus Status,
    DateTimeOffset AvailableFrom,
    DateTimeOffset AvailableUntil,
    int Started,
    int Completed,
    int Terminated,
    ScoreSummaryDto Scores);
