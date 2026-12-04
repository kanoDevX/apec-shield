using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Questions;

internal sealed class CalculatedPreviewRequestValidator : RequestValidator<CalculatedPreviewRequest>
{
    public const int MaxSamples = 20;

    public CalculatedPreviewRequestValidator()
    {
        RuleFor(r => r.Definition).NotNull()
            .Custom((key, context) => CalculatedKeyFailure.Report(key!, context, "definition"));
        RuleFor(r => r.Samples).InclusiveBetween(1, MaxSamples);
        RuleFor(r => r.Text).MaximumLength(DomainLimits.QuestionText);
        RuleFor(r => r.Language).IsInEnum();
    }
}
