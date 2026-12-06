using ApecShield.Domain.Compliance;

namespace ApecShield.Application.Features.Compliance;

public sealed record ConsentDocumentStatusDto(LegalDocumentKind Kind, int CurrentVersion, int? AcceptedVersion, DateTimeOffset? AcceptedAt,
    bool Required);
