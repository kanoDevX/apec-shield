using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Academic;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Academic;

internal sealed class SaveSemesterRequestValidator : RequestValidator<SaveSemesterRequest>
{
    public SaveSemesterRequestValidator()
    {
        RuleFor(r => r.AcademicYearId).NotEmpty();
        RuleFor(r => r.Term).IsInEnum();
        RuleFor(r => r.Name).NotEmpty().MaximumLength(DomainLimits.SemesterName);
        RuleFor(r => r.EndsOn).GreaterThan(r => r.StartsOn).WithErrorCode(Semester.DatesInvalidCode);
    }
}
