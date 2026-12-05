namespace ApecShield.Application.Features.Compliance;

/// <summary>
/// The caller's consent state. <see cref="Required"/> is true when a privacy notice is in force
/// (<see cref="CurrentVersion"/> &gt; 0) and the caller has not accepted that version.
/// </summary>
public sealed record ConsentStatusDto(int CurrentVersion, int? AcceptedVersion, DateTimeOffset? AcceptedAt, bool Required);
