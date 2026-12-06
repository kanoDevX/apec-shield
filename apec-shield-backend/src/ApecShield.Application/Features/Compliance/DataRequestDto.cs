using ApecShield.Domain.Compliance;

namespace ApecShield.Application.Features.Compliance;

/// <summary>
/// A data subject request. <see cref="DueAt"/> is when the college should have answered; <see cref="Explanation"/> tells the
/// person, in their language, what the outcome means (for an erasure: what had to be kept and why).
/// </summary>
public sealed record DataRequestDto(Guid Id, Guid UserId, DataRequestKind Kind, DataRequestStatus Status, DateTimeOffset RequestedAt,
    DateTimeOffset? ProcessedAt, string? Note, bool DownloadAvailable, DateTimeOffset? DownloadExpiresAt, DateTimeOffset DueAt,
    string? RequestNote = null, string? Explanation = null);
