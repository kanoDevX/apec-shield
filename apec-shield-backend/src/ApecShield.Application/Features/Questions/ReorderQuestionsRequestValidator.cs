using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Questions;

internal sealed class ReorderQuestionsRequestValidator : RequestValidator<ReorderQuestionsRequest>
{
    public ReorderQuestionsRequestValidator() =>
        RuleFor(r => r.QuestionIds).NotEmpty()
            .Must(ids => ids.Count <= DomainLimits.MaxQuestionsPerTest).WithErrorCode("TOO_MANY_QUESTIONS")
            .Must(ids => ids.Distinct().Count() == ids.Count).WithErrorCode("DUPLICATE_QUESTION");
}
