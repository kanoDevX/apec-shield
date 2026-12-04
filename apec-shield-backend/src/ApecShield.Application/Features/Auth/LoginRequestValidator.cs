using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Auth;

internal sealed class LoginRequestValidator : RequestValidator<LoginRequest>
{
    public LoginRequestValidator()
    {
        RuleFor(r => r.UserName).NotEmpty().MaximumLength(64);
        RuleFor(r => r.Password).NotEmpty().MaximumLength(128);
    }
}
