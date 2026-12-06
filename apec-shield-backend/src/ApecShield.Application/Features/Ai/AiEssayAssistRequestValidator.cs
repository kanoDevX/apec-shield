using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Ai;

internal sealed class AiEssayAssistRequestValidator : RequestValidator<AiEssayAssistRequest>
{
    public AiEssayAssistRequestValidator()
    {
        RuleFor(r => r.TestId).NotEmpty();
        RuleFor(r => r.QuestionId).NotEmpty();
        RuleFor(r => r.AttemptIds!.Count).InclusiveBetween(1, AiEssayAssistRequest.MaxEssays).When(r => r.AttemptIds is not null)
            .WithName("attemptIds").WithErrorCode("OUT_OF_RANGE");
    }
}
