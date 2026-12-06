using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Compliance;

internal sealed class RecordGuardianConsentRequestValidator : RequestValidator<RecordGuardianConsentRequest>
{
    public RecordGuardianConsentRequestValidator() =>
        RuleFor(r => r.DocumentRef).NotEmpty().MaximumLength(DomainLimits.GuardianDocumentRef).WithErrorCode("GUARDIAN_CONSENT_DOCUMENT_REQUIRED");
}
