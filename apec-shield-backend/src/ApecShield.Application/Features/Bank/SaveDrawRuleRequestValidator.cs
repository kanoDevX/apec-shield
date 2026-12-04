using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Bank;

internal sealed class SaveDrawRuleRequestValidator : RequestValidator<SaveDrawRuleRequest>
{
    public SaveDrawRuleRequestValidator()
    {
        RuleFor(r => r.CategoryId).NotEmpty();
        RuleFor(r => r.Count).InclusiveBetween(1, DomainLimits.MaxDrawCount);
        RuleFor(r => r.Difficulty).IsInEnum().When(r => r.Difficulty is not null);
        RuleFor(r => r.Tags).ValidTags();
        RuleFor(r => r.PointsEach).InclusiveBetween(0.5m, 100m)
            .Must(p => p * 2 == decimal.Truncate(p!.Value * 2)).WithErrorCode("POINTS_STEP")
            .When(r => r.PointsEach is not null);
    }
}
