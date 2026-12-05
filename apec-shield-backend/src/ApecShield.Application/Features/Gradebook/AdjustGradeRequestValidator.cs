using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Gradebook;

internal sealed class AdjustGradeRequestValidator : RequestValidator<AdjustGradeRequest>
{
    public AdjustGradeRequestValidator()
    {
        RuleFor(r => r.AdjustedPercent).InclusiveBetween(0, 100).WithErrorCode("GRADEBOOK_ADJUSTMENT_INVALID");
        RuleFor(r => r.Comment).NotEmpty().WithErrorCode("GRADEBOOK_COMMENT_REQUIRED")
            .MaximumLength(DomainLimits.AdjustmentComment).When(r => !r.Remove);
    }
}
