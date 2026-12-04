using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Results;

internal sealed class GradeAttemptRequestValidator : RequestValidator<GradeAttemptRequest>
{
    public GradeAttemptRequestValidator()
    {
        RuleFor(r => r.Items).NotEmpty().Must(i => i.Count <= GradeAttemptRequest.MaxItems)
            .Must(i => i.Select(x => x.QuestionId).Distinct().Count() == i.Count).WithErrorCode("GRADE_ITEMS_DUPLICATE");
        RuleForEach(r => r.Items).ChildRules(item =>
        {
            item.RuleFor(i => i.QuestionId).NotEmpty();
            item.RuleFor(i => i.Points).GreaterThanOrEqualTo(0).PrecisionScale(9, 2, ignoreTrailingZeros: true);
            item.RuleFor(i => i.Comment).MaximumLength(DomainLimits.TeacherComment);
        });
    }
}
