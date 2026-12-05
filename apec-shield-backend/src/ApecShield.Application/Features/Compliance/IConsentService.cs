using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Compliance;

/// <summary>Privacy notice consent (F19): accepted on first login and again whenever <c>Privacy.PolicyVersion</c> changes.</summary>
public interface IConsentService
{
    Task<ConsentStatusDto> StatusAsync(Guid userId, CancellationToken cancellationToken);

    /// <summary>Cached check used on every request.</summary>
    Task<bool> IsRequiredAsync(Guid userId, CancellationToken cancellationToken);

    Task<Result<ConsentStatusDto>> AcceptAsync(Guid userId, AcceptConsentRequest request, string? ipHash,
        CancellationToken cancellationToken);
}
