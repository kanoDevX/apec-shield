using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Results;

/// <summary>
/// Everything about one attempt for the owning teacher. Network data is limited to the user agent and
/// the keyed hash of the IP address (the raw IP is never stored).
/// </summary>
public sealed record AttemptDetailDto(
    Guid AttemptId,
    Guid TestId,
    string TestTitle,
    Guid StudentId,
    string FullName,
    string UserName,
    int AttemptNumber,
    AttemptStatus Status,
    string? EndedReason,
    DateTimeOffset StartedAt,
    DateTimeOffset DeadlineAt,
    DateTimeOffset? EndedAt,
    int RemainingSeconds,
    decimal? Score,
    decimal? MaxScore,
    decimal? Percent,
    bool? Passed,
    GradingStatus GradingStatus,
    int ViolationCount,
    int WarningCount,
    bool Flagged,
    int RestoreCount,
    string? StartUserAgent,
    string? StartIpHash,
    IReadOnlyList<AttemptQuestionReviewDto> Questions,
    IReadOnlyList<QuestionVisitDto> Visits,
    IReadOnlyList<ViolationEventDto> Violations,
    IReadOnlyList<RestorationDto> Restorations,
    IntegrityReportDto? Integrity);
