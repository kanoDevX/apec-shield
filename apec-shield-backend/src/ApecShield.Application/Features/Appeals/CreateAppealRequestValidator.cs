using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Appeals;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Appeals;

internal sealed class CreateAppealRequestValidator : RequestValidator<CreateAppealRequest>
{
    public CreateAppealRequestValidator()
    {
        RuleFor(r => r.QuestionId).NotEmpty();
        RuleFor(r => r.Text).NotEmpty().Must(t => t.Trim().Length is >= Appeal.MinTextLength and <= DomainLimits.AppealText)
            .WithErrorCode("APPEAL_TEXT_INVALID");
    }
}
