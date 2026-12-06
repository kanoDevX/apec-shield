using ApecShield.Application.Common.Results;
using ApecShield.Domain.Compliance;

namespace ApecShield.Application.Features.Compliance;

/// <summary>
/// Versioned legal texts per kind and language (spec §14 #01, #02, #04), written in Markdown by the Admin and shown
/// publicly as sanitised HTML.
/// </summary>
public interface ILegalDocumentService
{
    /// <summary>The requested version (default: the one in force) in <paramref name="language"/>, falling back to English.</summary>
    Task<Result<LegalDocumentDto>> GetAsync(LegalDocumentKind kind, string language, int? version, CancellationToken cancellationToken);

    /// <summary>Published versions, newest first.</summary>
    Task<IReadOnlyList<LegalVersionDto>> VersionsAsync(LegalDocumentKind kind, CancellationToken cancellationToken);

    /// <summary>All texts of a kind with their Markdown source (Admin).</summary>
    Task<IReadOnlyList<LegalDocumentDto>> ListAsync(LegalDocumentKind kind, CancellationToken cancellationToken);

    Task<Result<LegalDocumentDto>> SaveAsync(LegalDocumentKind kind, int version, string language, SaveLegalDocumentRequest request,
        CancellationToken cancellationToken);

    /// <summary>
    /// Puts a version in force. For the privacy notice and the terms every user must accept it again on their next request
    /// (<c>403 CONSENT_REQUIRED</c> until then).
    /// </summary>
    Task<Result<LegalVersionDto>> PublishAsync(LegalDocumentKind kind, int version, CancellationToken cancellationToken);

    CookieRegistryDto CookieRegistry();
}
