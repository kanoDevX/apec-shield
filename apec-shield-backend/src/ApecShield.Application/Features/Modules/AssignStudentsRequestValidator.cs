using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Modules;

internal sealed class AssignStudentsRequestValidator : RequestValidator<AssignStudentsRequest>
{
    public const int MaxPerRequest = 500;

    public AssignStudentsRequestValidator() =>
        RuleFor(r => r.StudentIds).NotEmpty().Must(ids => ids.Count <= MaxPerRequest).WithErrorCode("TOO_MANY_STUDENTS");
}
