using ApecShield.Application.Common;
using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Compliance;

internal sealed class AcceptConsentRequestValidator : RequestValidator<AcceptConsentRequest>
{
    public AcceptConsentRequestValidator()
    {
        RuleFor(r => r.Version).GreaterThan(0).WithErrorCode("CONSENT_VERSION_INVALID");
        RuleFor(r => r.Language).NotEmpty().Must(LanguageCodes.IsSupported).WithErrorCode("LANGUAGE_UNSUPPORTED");
        RuleFor(r => r.Kind).Must(LegalKinds.NeedsAcceptance).WithErrorCode("CONSENT_KIND_INVALID");
    }
}
