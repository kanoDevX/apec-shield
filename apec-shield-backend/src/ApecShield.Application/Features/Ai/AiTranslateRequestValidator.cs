using ApecShield.Application.Common;
using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Ai;

internal sealed class AiTranslateRequestValidator : RequestValidator<AiTranslateRequest>
{
    public AiTranslateRequestValidator()
    {
        RuleFor(r => r).Must(r => (r.TestId is null) != (r.QuestionIds is null or { Count: 0 }))
            .WithName("testId").WithErrorCode("AI_TARGET_REQUIRED");
        RuleFor(r => r.QuestionIds!.Count).LessThanOrEqualTo(DomainLimits.MaxQuestionsPerTest).When(r => r.QuestionIds is not null)
            .WithName("questionIds").WithErrorCode("OUT_OF_RANGE");
        RuleFor(r => r.TargetLanguage).NotEmpty().Must(LanguageCodes.IsSupported).WithErrorCode("LANGUAGE_UNSUPPORTED");
    }
}
