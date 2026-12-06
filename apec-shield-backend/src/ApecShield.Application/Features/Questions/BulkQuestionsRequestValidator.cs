using ApecShield.Domain.Questions;
using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Questions;

internal sealed class BulkQuestionsRequestValidator : RequestValidator<BulkQuestionsRequest>
{
    public const int MaxPerRequest = 200;

    public BulkQuestionsRequestValidator()
    {
        RuleFor(r => r.Questions).NotEmpty().Must(q => q.Count <= MaxPerRequest).WithErrorCode("TOO_MANY_QUESTIONS");
        RuleForEach(r => r.Questions).SetValidator(new SaveQuestionRequestValidator());
        RuleFor(r => r.Source).Must(s => s.IsAi()).WithErrorCode("QUESTION_SOURCE_INVALID");
    }
}
