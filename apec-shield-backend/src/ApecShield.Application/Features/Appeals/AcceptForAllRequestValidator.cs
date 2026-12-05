using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Appeals;

internal sealed class AcceptForAllRequestValidator : RequestValidator<AcceptForAllRequest>
{
    public AcceptForAllRequestValidator()
    {
        RuleFor(r => r.QuestionId).NotEmpty();
        RuleFor(r => r.Reply).MaximumLength(DomainLimits.AppealText);
    }
}
