using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Accommodations;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Accommodations;

internal sealed class SaveAccommodationRequestValidator : RequestValidator<SaveAccommodationRequest>
{
    public SaveAccommodationRequestValidator()
    {
        RuleFor(r => r.TimeMultiplier).InclusiveBetween(StudentAccommodation.MinMultiplier, StudentAccommodation.MaxMultiplier)
            .PrecisionScale(3, 2, ignoreTrailingZeros: true).When(r => r.TimeMultiplier is not null);
        RuleFor(r => r.ExtraMinutes).InclusiveBetween(0, StudentAccommodation.MaxExtraMinutes).When(r => r.ExtraMinutes is not null);
        RuleFor(r => r).Must(r => r.TimeMultiplier is not null || r.ExtraMinutes is not null)
            .WithName("timeMultiplier").WithErrorCode("ACCOMMODATION_EMPTY");
        RuleFor(r => r.Note).MaximumLength(DomainLimits.AccommodationNote);
    }
}
