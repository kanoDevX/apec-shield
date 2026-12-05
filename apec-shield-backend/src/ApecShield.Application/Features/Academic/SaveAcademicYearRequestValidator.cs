using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Academic;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Academic;

internal sealed class SaveAcademicYearRequestValidator : RequestValidator<SaveAcademicYearRequest>
{
    public SaveAcademicYearRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(DomainLimits.AcademicYearName);
        RuleFor(r => r.EndsOn).GreaterThan(r => r.StartsOn).WithErrorCode(AcademicYear.DatesInvalidCode);
    }
}
