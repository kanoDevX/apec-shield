using ApecShield.Domain.Compliance;

namespace ApecShield.Application.Features.Compliance;

public sealed record DataRequestDto(Guid Id, Guid UserId, DataRequestKind Kind, DataRequestStatus Status, DateTimeOffset RequestedAt,
    DateTimeOffset? ProcessedAt, string? Note, bool DownloadAvailable, DateTimeOffset? DownloadExpiresAt);
