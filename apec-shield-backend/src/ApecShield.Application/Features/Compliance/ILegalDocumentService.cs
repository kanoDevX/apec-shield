using ApecShield.Application.Common.Results;
using ApecShield.Domain.Compliance;

namespace ApecShield.Application.Features.Compliance;

/// <summary>Versioned legal texts per language (privacy notice), written by the Admin and shown publicly.</summary>
public interface ILegalDocumentService
{
    /// <summary>The requested version (default: the one in force) in <paramref name="language"/>, falling back to English.</summary>
    Task<Result<LegalDocumentDto>> GetAsync(LegalDocumentKind kind, string language, int? version, CancellationToken cancellationToken);

    Task<IReadOnlyList<LegalDocumentDto>> ListAsync(LegalDocumentKind kind, CancellationToken cancellationToken);

    Task<Result<LegalDocumentDto>> SaveAsync(LegalDocumentKind kind, int version, string language, SaveLegalDocumentRequest request,
        CancellationToken cancellationToken);
}
