using ApecShield.Domain.Questions;
using ApecShield.Application.Common.Validation;
using ApecShield.Application.Features.Questions;
using FluentValidation;

namespace ApecShield.Application.Features.Bank;

internal sealed class SaveBankQuestionRequestValidator : RequestValidator<SaveBankQuestionRequest>
{
    public SaveBankQuestionRequestValidator()
    {
        RuleFor(r => r.CategoryId).NotEmpty();
        RuleFor(r => r.Question).NotNull().SetValidator(new SaveQuestionRequestValidator());
        RuleFor(r => r.Tags).ValidTags();
        RuleFor(r => r.Source!.Value).Must(s => s.IsAi()).When(r => r.Source is not null).WithName("source")
            .WithErrorCode("QUESTION_SOURCE_INVALID");
    }
}
