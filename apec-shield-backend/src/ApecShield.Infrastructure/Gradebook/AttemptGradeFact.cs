using ApecShield.Domain.Attempts;

namespace ApecShield.Infrastructure.Gradebook;

/// <summary>What the gradebook needs of one attempt.</summary>
internal sealed record AttemptGradeFact(
    Guid StudentId,
    Guid TestId,
    int AttemptNumber,
    AttemptStatus Status,
    decimal? Percent,
    GradingStatus GradingStatus,
    int ViolationCount);
