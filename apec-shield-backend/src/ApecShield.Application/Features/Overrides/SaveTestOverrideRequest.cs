namespace ApecShield.Application.Features.Overrides;

/// <summary>
/// An exception for one student or one group (exactly one of <c>StudentId</c> / <c>GroupId</c>): another window,
/// another duration and/or extra attempts. <c>Reason</c> is required and audited.
/// </summary>
public sealed record SaveTestOverrideRequest(
    string Reason,
    Guid? StudentId = null,
    Guid? GroupId = null,
    DateTimeOffset? AvailableFrom = null,
    DateTimeOffset? AvailableUntil = null,
    int? DurationMinutes = null,
    int? ExtraAttempts = null);
