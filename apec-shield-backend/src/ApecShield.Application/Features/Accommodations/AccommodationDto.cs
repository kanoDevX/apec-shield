namespace ApecShield.Application.Features.Accommodations;

/// <summary>A student's standing accommodation as Admin sees it (with the private note).</summary>
public sealed record AccommodationDto(
    Guid StudentId,
    string FullName,
    string UserName,
    decimal? TimeMultiplier,
    int? ExtraMinutes,
    string? Note,
    DateTimeOffset UpdatedAt);
