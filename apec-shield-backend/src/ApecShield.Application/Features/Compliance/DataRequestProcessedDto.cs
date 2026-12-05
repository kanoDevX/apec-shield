namespace ApecShield.Application.Features.Compliance;

/// <summary>
/// A processed request. <see cref="DownloadToken"/> (exports only) is shown once and never stored: the link
/// <c>/api/v1/data-exports/{token}</c> works a single time, for the Admin or the person concerned, within 24 hours.
/// </summary>
public sealed record DataRequestProcessedDto(DataRequestDto Request, string? DownloadToken);
