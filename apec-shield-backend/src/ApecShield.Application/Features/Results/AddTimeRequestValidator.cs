using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Results;

internal sealed class AddTimeRequestValidator : RequestValidator<AddTimeRequest>
{
    public AddTimeRequestValidator()
    {
        RuleFor(r => r.Minutes).InclusiveBetween(1, AddTimeRequest.MaxMinutes);
        RuleFor(r => r.Reason).NotEmpty()
            .Must(r => r.Trim().Length >= TeacherActionRequest.MinReasonLength).WithErrorCode("REASON_TOO_SHORT")
            .MaximumLength(TeacherActionRequest.MaxReasonLength);
    }
}
