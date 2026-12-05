using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Appeals;

internal sealed class ResolveAppealRequestValidator : RequestValidator<ResolveAppealRequest>
{
    public ResolveAppealRequestValidator()
    {
        RuleFor(r => r.Decision).IsInEnum();
        RuleFor(r => r.Reply).MaximumLength(DomainLimits.AppealText);
        RuleFor(r => r.Reply).NotEmpty().When(r => r.Decision == AppealDecision.Reject).WithErrorCode("APPEAL_REPLY_REQUIRED");
        RuleFor(r => r.Regrade).Null().When(r => r.Decision == AppealDecision.Reject).WithErrorCode("APPEAL_REGRADE_ON_REJECT");
        RuleFor(r => r.Regrade!.Points).GreaterThanOrEqualTo(0).When(r => r.Regrade is not null)
            .WithErrorCode("GRADE_POINTS_INVALID");
    }
}
