using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Results;

internal sealed class TeacherActionRequestValidator : RequestValidator<TeacherActionRequest>
{
    public TeacherActionRequestValidator()
    {
        RuleFor(r => r.Reason).NotEmpty()
            .Must(r => r.Trim().Length >= TeacherActionRequest.MinReasonLength).WithErrorCode("REASON_TOO_SHORT")
            .MaximumLength(TeacherActionRequest.MaxReasonLength);
    }
}
