using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Ai;

internal sealed class AiCalculatedVariantsRequestValidator : RequestValidator<AiCalculatedVariantsRequest>
{
    public AiCalculatedVariantsRequestValidator() => RuleFor(r => r.QuestionId).NotEmpty();
}
