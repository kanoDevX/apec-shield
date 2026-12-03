using FluentValidation;

namespace ApecShield.Application.Features.Questions;

internal sealed class BulkQuestionsRequestValidator : AbstractValidator<BulkQuestionsRequest>
{
    public const int MaxPerRequest = 200;

    public BulkQuestionsRequestValidator()
    {
        RuleFor(r => r.Questions).NotEmpty().Must(q => q.Count <= MaxPerRequest).WithErrorCode("TOO_MANY_QUESTIONS");
        RuleForEach(r => r.Questions).SetValidator(new SaveQuestionRequestValidator());
    }
}
