namespace ApecShield.Application.Features.Compliance;

/// <summary>
/// The caller's consent state. The top-level version fields describe the privacy notice (kept from prompt 14);
/// <see cref="Documents"/> lists every text that needs acceptance. <see cref="Required"/> is true while any of them has a
/// version in force that the caller has not accepted.
/// </summary>
public sealed record ConsentStatusDto(int CurrentVersion, int? AcceptedVersion, DateTimeOffset? AcceptedAt, bool Required,
    IReadOnlyList<ConsentDocumentStatusDto> Documents);
