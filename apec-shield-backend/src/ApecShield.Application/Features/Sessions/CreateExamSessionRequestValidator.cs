using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using ApecShield.Domain.Sessions;
using FluentValidation;

namespace ApecShield.Application.Features.Sessions;

internal sealed class CreateExamSessionRequestValidator : RequestValidator<CreateExamSessionRequest>
{
    public CreateExamSessionRequestValidator()
    {
        RuleFor(r => r.Room).NotEmpty().MaximumLength(DomainLimits.Room);
        RuleFor(r => r.LateJoinCutoffMinutes).InclusiveBetween(0, ExamSession.MaxLateJoinCutoffMinutes);
        RuleFor(r => r.LateJoinTimeMode).IsInEnum();
    }
}
