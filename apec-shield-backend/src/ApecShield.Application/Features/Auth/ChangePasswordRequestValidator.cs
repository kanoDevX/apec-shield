using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Auth;

internal sealed class ChangePasswordRequestValidator : RequestValidator<ChangePasswordRequest>
{
    public ChangePasswordRequestValidator()
    {
        RuleFor(r => r.CurrentPassword).NotEmpty().MaximumLength(128);
        RuleFor(r => r.NewPassword).NotEmpty().MinimumLength(10).MaximumLength(128);
        RuleFor(r => r.NewPassword).NotEqual(r => r.CurrentPassword).WithErrorCode("PASSWORD_UNCHANGED");
    }
}
