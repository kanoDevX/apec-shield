using FluentValidation;

namespace ApecShield.Application.Features.Admin.Users;

internal sealed class ReasonRequestValidator : AbstractValidator<ReasonRequest>
{
    public ReasonRequestValidator()
    {
        RuleFor(r => r.Reason).NotEmpty().MinimumLength(5).MaximumLength(Domain.Common.DomainLimits.Reason);
    }
}
