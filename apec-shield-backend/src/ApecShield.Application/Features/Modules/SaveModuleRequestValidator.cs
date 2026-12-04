using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Modules;

internal sealed class SaveModuleRequestValidator : RequestValidator<SaveModuleRequest>
{
    public SaveModuleRequestValidator()
    {
        RuleFor(r => r.SubjectName).NotEmpty().MaximumLength(DomainLimits.SubjectName);
        RuleFor(r => r.Code).NotEmpty().MaximumLength(DomainLimits.ModuleCode)
            .Matches("^[A-Za-z0-9\u0400-\u04FF][A-Za-z0-9\u0400-\u04FF ._/-]*$").WithErrorCode("MODULE_CODE_FORMAT");
        RuleFor(r => r.Description).MaximumLength(DomainLimits.Description);
    }
}
