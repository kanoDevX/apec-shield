using ApecShield.Application.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Admin.Users;

internal sealed class UpdateUserRequestValidator : AbstractValidator<UpdateUserRequest>
{
    public UpdateUserRequestValidator()
    {
        RuleFor(r => r.FullName).NotEmpty().MaximumLength(Domain.Common.DomainLimits.FullName);
        RuleFor(r => r.PreferredLanguage).Must(LanguageCodes.IsSupported).WithErrorCode("LANGUAGE_UNSUPPORTED");
    }
}
