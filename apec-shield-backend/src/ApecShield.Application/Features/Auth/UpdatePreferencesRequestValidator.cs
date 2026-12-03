using ApecShield.Application.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Auth;

internal sealed class UpdatePreferencesRequestValidator : AbstractValidator<UpdatePreferencesRequest>
{
    public UpdatePreferencesRequestValidator()
    {
        RuleFor(r => r.PreferredLanguage).NotEmpty().Must(LanguageCodes.IsSupported)
            .WithErrorCode("LANGUAGE_UNSUPPORTED");
    }
}
