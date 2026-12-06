namespace ApecShield.Application.Features.Admin.Overview;

public sealed record AdminOverviewDto(
    int Teachers,
    int Students,
    int InactiveUsers,
    int LockedOutUsers,
    int ActiveAttempts,
    int AiJobsQueued,
    int AiJobsProcessing,
    int AiJobsFailedLast24Hours,
    DateTimeOffset GeneratedAt,
    IReadOnlyList<string>? MissingBusinessDetails = null,
    int MinorsWithoutGuardianConsent = 0);
