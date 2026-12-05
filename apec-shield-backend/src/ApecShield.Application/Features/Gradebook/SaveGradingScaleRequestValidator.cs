using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using ApecShield.Domain.Gradebook;
using FluentValidation;

namespace ApecShield.Application.Features.Gradebook;

internal sealed class SaveGradingScaleRequestValidator : RequestValidator<SaveGradingScaleRequest>
{
    public SaveGradingScaleRequestValidator()
    {
        RuleFor(r => r.Name).NotEmpty().MaximumLength(DomainLimits.GradingScaleName);
        RuleFor(r => r.Bands).NotNull()
            .Must(b => b.Count is >= 2 and <= DomainLimits.MaxGradeBands).WithErrorCode(GradingScale.BandsInvalidCode)
            .Must(b => b.Any(x => x is not null && x.MinPercent == 0)).WithErrorCode(GradingScale.BandsInvalidCode)
            .Must(b => b.Where(x => x is not null).Select(x => x.MinPercent).Distinct().Count() == b.Count)
            .WithErrorCode(GradingScale.BandsInvalidCode);
        RuleForEach(r => r.Bands).NotNull().ChildRules(band =>
        {
            band.RuleFor(b => b.MinPercent).InclusiveBetween(0, 100);
            band.RuleFor(b => b.Letter).NotEmpty().MaximumLength(DomainLimits.GradeLetter);
            band.RuleFor(b => b.Gpa).InclusiveBetween(0, 5);
            band.RuleFor(b => b.Traditional).InclusiveBetween(1, 5);
        });
    }
}
