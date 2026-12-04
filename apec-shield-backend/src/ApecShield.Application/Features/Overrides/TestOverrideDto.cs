namespace ApecShield.Application.Features.Overrides;

/// <summary>A teacher's override of a test for one student or group.</summary>
public sealed record TestOverrideDto(
    Guid Id,
    Guid? StudentId,
    string? StudentName,
    Guid? GroupId,
    string? GroupName,
    DateTimeOffset? AvailableFrom,
    DateTimeOffset? AvailableUntil,
    int? DurationMinutes,
    int? ExtraAttempts,
    string Reason,
    DateTimeOffset CreatedAt);
