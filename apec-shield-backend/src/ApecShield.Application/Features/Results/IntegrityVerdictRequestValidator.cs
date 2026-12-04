using ApecShield.Domain.Common;
using ApecShield.Domain.Integrity;
using FluentValidation;

namespace ApecShield.Application.Features.Results;

internal sealed class IntegrityVerdictRequestValidator : AbstractValidator<IntegrityVerdictRequest>
{
    public IntegrityVerdictRequestValidator()
    {
        RuleFor(r => r.Verdict).IsInEnum().Must(v => v is TeacherVerdict.Cleared or TeacherVerdict.Confirmed);
        RuleFor(r => r.Note).MaximumLength(DomainLimits.TeacherComment);
    }
}
