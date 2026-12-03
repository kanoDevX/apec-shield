using FluentValidation;

namespace ApecShield.Application.Features.Auth;

internal sealed class MfaEnableRequestValidator : AbstractValidator<MfaEnableRequest>
{
    public MfaEnableRequestValidator()
    {
        RuleFor(r => r.Code).NotEmpty().Matches("^[0-9]{6}$").WithErrorCode("MFA_CODE_FORMAT");
    }
}
