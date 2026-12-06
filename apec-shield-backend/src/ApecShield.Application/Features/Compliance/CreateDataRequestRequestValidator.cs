using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Compliance;

internal sealed class CreateDataRequestRequestValidator : RequestValidator<CreateDataRequestRequest>
{
    public CreateDataRequestRequestValidator()
    {
        RuleFor(r => r.Kind).IsInEnum();
        RuleFor(r => r.Note).MaximumLength(DomainLimits.DataRequestNote);
    }
}
