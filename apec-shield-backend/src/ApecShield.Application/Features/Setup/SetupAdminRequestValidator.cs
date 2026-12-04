using ApecShield.Application.Common.Validation;
using ApecShield.Application.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Setup;

internal sealed class SetupAdminRequestValidator : RequestValidator<SetupAdminRequest>
{
    public SetupAdminRequestValidator()
    {
        RuleFor(r => r.BootstrapSecret).NotEmpty().MaximumLength(512);
        RuleFor(r => r.UserName).NotEmpty().Length(3, 64).Matches("^[a-z0-9._-]+$").WithErrorCode("USERNAME_FORMAT");
        RuleFor(r => r.FullName).NotEmpty().MaximumLength(Domain.Common.DomainLimits.FullName);
        RuleFor(r => r.Password).NotEmpty().MinimumLength(10).MaximumLength(128);
        RuleFor(r => r.PreferredLanguage).Must(LanguageCodes.IsSupported).WithErrorCode("LANGUAGE_UNSUPPORTED");
    }
}
