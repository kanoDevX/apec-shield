using ApecShield.Domain.Documents;

namespace ApecShield.Application.Features.Documents;

/// <summary>Public answer of the QR check: whether the document is genuine, its type and issue date only.</summary>
public sealed record DocumentVerificationDto(bool Valid, DocumentKind? Kind, DateTimeOffset? IssuedAt);
