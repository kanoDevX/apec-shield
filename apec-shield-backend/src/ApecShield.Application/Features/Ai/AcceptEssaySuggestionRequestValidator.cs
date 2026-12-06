using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Ai;

internal sealed class AcceptEssaySuggestionRequestValidator : RequestValidator<AcceptEssaySuggestionRequest>
{
    public AcceptEssaySuggestionRequestValidator()
    {
        RuleFor(r => r.Points).GreaterThanOrEqualTo(0).When(r => r.Points is not null);
        RuleFor(r => r.Comment).MaximumLength(DomainLimits.TeacherComment);
    }
}
