using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Admin.Groups;

internal sealed class SaveGroupRequestValidator : RequestValidator<SaveGroupRequest>
{
    public SaveGroupRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(Domain.Common.DomainLimits.GroupName);
        RuleFor(r => r.AdmissionYear).InclusiveBetween(2000, 2100);
    }
}
