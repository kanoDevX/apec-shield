namespace ApecShield.Domain.Attempts;

/// <summary>Input for <see cref="Attempt.Start"/>; questions are already selected and shuffled.</summary>
public sealed record AttemptStart(
    Guid TestId,
    Guid StudentId,
    int AttemptNumber,
    DateTimeOffset Now,
    DateTimeOffset DeadlineAt,
    string SessionTokenHash,
    IReadOnlyList<AttemptQuestionSeed> Questions,
    string? IpHash = null,
    string? UserAgent = null,
    bool IsPractice = false,
    Guid? ExamSessionId = null,
    bool AwaitingEntry = false,
    decimal TimeMultiplier = 1m,
    int AccommodationMinutes = 0,
    bool HasOverride = false);
