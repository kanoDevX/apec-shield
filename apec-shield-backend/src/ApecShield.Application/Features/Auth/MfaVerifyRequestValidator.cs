using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Auth;

internal sealed class MfaVerifyRequestValidator : RequestValidator<MfaVerifyRequest>
{
    public MfaVerifyRequestValidator()
    {
        RuleFor(r => r).Must(r => string.IsNullOrWhiteSpace(r.Code) != string.IsNullOrWhiteSpace(r.RecoveryCode))
            .WithErrorCode("MFA_CODE_OR_RECOVERY_REQUIRED").OverridePropertyName("code");
        RuleFor(r => r.Code).Matches("^[0-9]{6}$").When(r => !string.IsNullOrWhiteSpace(r.Code)).WithErrorCode("MFA_CODE_FORMAT");
        RuleFor(r => r.RecoveryCode).MaximumLength(32);
    }
}
