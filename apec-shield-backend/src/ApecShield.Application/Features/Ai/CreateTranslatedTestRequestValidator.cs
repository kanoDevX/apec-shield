using ApecShield.Application.Common.Validation;
using ApecShield.Application.Features.Questions;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Ai;

internal sealed class CreateTranslatedTestRequestValidator : RequestValidator<CreateTranslatedTestRequest>
{
    public CreateTranslatedTestRequestValidator()
    {
        RuleFor(r => r.Title).MaximumLength(DomainLimits.TestTitle);
        RuleFor(r => r.Questions).NotEmpty();
        RuleFor(r => r.Questions.Count).LessThanOrEqualTo(DomainLimits.MaxQuestionsPerTest).WithName("questions")
            .When(r => r.Questions is not null);
        RuleForEach(r => r.Questions).SetValidator(new SaveQuestionRequestValidator());
    }
}
