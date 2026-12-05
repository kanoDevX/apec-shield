using ApecShield.Domain.Compliance;

namespace ApecShield.Application.Features.Compliance;

public sealed record LegalDocumentDto(LegalDocumentKind Kind, int Version, string Language, string Title, string Body,
    DateTimeOffset UpdatedAt);
