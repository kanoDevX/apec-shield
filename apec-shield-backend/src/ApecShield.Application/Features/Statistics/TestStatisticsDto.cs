namespace ApecShield.Application.Features.Statistics;

/// <summary>
/// Statistics of a test over each student's latest finished attempt (voided attempts excluded).
/// <c>Completed</c> = submitted or timed out; <c>Terminated</c> = ended by a violation, lost connection or the teacher.
/// </summary>
public sealed record TestStatisticsDto(
    Guid TestId,
    string Title,
    decimal PassingPercent,
    int Assigned,
    int Started,
    int Completed,
    int Terminated,
    int PendingManual,
    ScoreSummaryDto Scores,
    long? AverageDurationSeconds,
    IReadOnlyList<HistogramBucketDto> Histogram,
    IReadOnlyList<ItemStatisticsDto> Items);
