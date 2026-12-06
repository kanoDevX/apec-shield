namespace ApecShield.Application.Features.Compliance;

/// <summary>Outcome of a CSV of consents (<c>UserName, DocumentRef</c>): rows recorded and rows refused with the reason.</summary>
public sealed record GuardianConsentImportResultDto(int Recorded, IReadOnlyList<GuardianConsentImportErrorDto> Errors);
