using ApecShield.Domain.Compliance;

namespace ApecShield.Application.Features.Compliance;

/// <summary>The version the user read (must be the one in force), the language it was shown in, and which text it is.</summary>
public sealed record AcceptConsentRequest(int Version, string Language, LegalDocumentKind Kind = LegalDocumentKind.Privacy);
