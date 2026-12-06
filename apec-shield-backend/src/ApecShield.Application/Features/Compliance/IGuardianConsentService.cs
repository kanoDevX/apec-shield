using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Compliance;

/// <summary>
/// Guardian consent of minors (spec §14 #17), managed by the Admin and audited. A student marked as a minor cannot sign in
/// until a consent is on file (<c>GUARDIAN_CONSENT_REQUIRED</c>).
/// </summary>
public interface IGuardianConsentService
{
    /// <summary>Minors without a consent on file.</summary>
    Task<IReadOnlyList<GuardianConsentDto>> MissingAsync(CancellationToken cancellationToken);

    Task<Result<GuardianConsentDto>> GetAsync(Guid studentId, CancellationToken cancellationToken);

    Task<Result<GuardianConsentDto>> RecordAsync(Guid studentId, RecordGuardianConsentRequest request, CancellationToken cancellationToken);

    Task<Result<GuardianConsentDto>> RevokeAsync(Guid studentId, string reason, CancellationToken cancellationToken);

    Task<Result<GuardianConsentImportResultDto>> ImportAsync(Stream csv, CancellationToken cancellationToken);
}
