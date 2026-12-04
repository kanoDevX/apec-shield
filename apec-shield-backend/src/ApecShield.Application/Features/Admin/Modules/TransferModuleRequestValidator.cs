using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Admin.Modules;

internal sealed class TransferModuleRequestValidator : RequestValidator<TransferModuleRequest>
{
    public TransferModuleRequestValidator()
    {
        RuleFor(r => r.NewTeacherId).NotEmpty();
        RuleFor(r => r.Reason).NotEmpty().MinimumLength(5).MaximumLength(Domain.Common.DomainLimits.Reason);
    }
}
