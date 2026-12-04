using ApecShield.Domain.Attempts;

namespace ApecShield.Infrastructure.Results;

/// <summary>Scalar columns of an attempt used by result lists, statistics and export.</summary>
internal sealed record AttemptFacts(
    Guid Id,
    Guid StudentId,
    int AttemptNumber,
    AttemptStatus Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? EndedAt,
    DateTimeOffset? SubmittedAt,
    decimal? Score,
    decimal? MaxScore,
    decimal? Percent,
    GradingStatus GradingStatus,
    int ViolationCount,
    int WarningCount,
    bool CheatingSuspected,
    int RestoreCount,
    decimal TimeMultiplier = 1m,
    int AccommodationMinutes = 0,
    bool HasOverride = false);
