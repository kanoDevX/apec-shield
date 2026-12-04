namespace ApecShield.Application.Features.Overrides;

/// <summary>
/// What one assigned student gets on a test after overrides and accommodation (F09): the teacher's overview.
/// <c>Adjustment</c> is the short label shown in results, e.g. "+50 % time, override".
/// </summary>
public sealed record StudentTermsDto(
    Guid StudentId,
    string FullName,
    string UserName,
    string? GroupName,
    DateTimeOffset AvailableFrom,
    DateTimeOffset AvailableUntil,
    int DurationMinutes,
    int MaxAttempts,
    decimal TimeMultiplier,
    int AccommodationMinutes,
    bool HasOverride,
    string? Adjustment);
