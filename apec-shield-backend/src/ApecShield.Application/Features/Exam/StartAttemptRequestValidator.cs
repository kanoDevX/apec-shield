using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Exam;

internal sealed class StartAttemptRequestValidator : RequestValidator<StartAttemptRequest>
{
    public StartAttemptRequestValidator()
    {
        RuleFor(r => r.AccessCode).MaximumLength(64);
        RuleFor(r => r.ClientInfo!.TimeZone).MaximumLength(64).When(r => r.ClientInfo is not null);
        RuleFor(r => r.ClientInfo!.ScreenWidth).InclusiveBetween(0, 100_000).When(r => r.ClientInfo?.ScreenWidth is not null);
        RuleFor(r => r.ClientInfo!.ScreenHeight).InclusiveBetween(0, 100_000).When(r => r.ClientInfo?.ScreenHeight is not null);
    }
}
