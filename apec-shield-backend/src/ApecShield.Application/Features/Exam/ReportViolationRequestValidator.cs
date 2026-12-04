using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Exam;

internal sealed class ReportViolationRequestValidator : RequestValidator<ReportViolationRequest>
{
    public ReportViolationRequestValidator()
    {
        RuleFor(r => r.Type).NotEmpty().MaximumLength(40);
        RuleFor(r => r.DurationMs).InclusiveBetween(0, 86_400_000).When(r => r.DurationMs is not null);
        RuleFor(r => r.Details).MaximumLength(ReportViolationRequest.MaxDetailsLength);
    }
}
