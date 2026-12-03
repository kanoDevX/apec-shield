using FluentValidation;

namespace ApecShield.Application.Features.Admin.Modules;

internal sealed class TransferModuleRequestValidator : AbstractValidator<TransferModuleRequest>
{
    public TransferModuleRequestValidator()
    {
        RuleFor(r => r.NewTeacherId).NotEmpty();
        RuleFor(r => r.Reason).NotEmpty().MinimumLength(5).MaximumLength(Domain.Common.DomainLimits.Reason);
    }
}
