using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Sessions;

internal sealed class JoinSessionRequestValidator : RequestValidator<JoinSessionRequest>
{
    public JoinSessionRequestValidator() =>
        RuleFor(r => r.Pin).NotEmpty().Matches("^[0-9]{6}$").WithErrorCode(SessionErrors.PinInvalidCode);
}
