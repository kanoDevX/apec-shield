using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Ai;

internal sealed class AiQualityReviewRequestValidator : RequestValidator<AiQualityReviewRequest>
{
    public AiQualityReviewRequestValidator() => RuleFor(r => r.TestId).NotEmpty();
}
