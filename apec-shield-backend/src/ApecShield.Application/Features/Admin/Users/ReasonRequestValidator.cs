using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Admin.Users;

internal sealed class ReasonRequestValidator : RequestValidator<ReasonRequest>
{
    public ReasonRequestValidator()
    {
        RuleFor(r => r.Reason).NotEmpty().MinimumLength(5).MaximumLength(Domain.Common.DomainLimits.Reason);
    }
}
