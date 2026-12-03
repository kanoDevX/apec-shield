using FluentValidation;

namespace ApecShield.Application.Features.Modules;

internal sealed class AssignStudentsRequestValidator : AbstractValidator<AssignStudentsRequest>
{
    public const int MaxPerRequest = 500;

    public AssignStudentsRequestValidator() =>
        RuleFor(r => r.StudentIds).NotEmpty().Must(ids => ids.Count <= MaxPerRequest).WithErrorCode("TOO_MANY_STUDENTS");
}
