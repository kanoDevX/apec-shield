using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using ApecShield.Domain.Tests;
using FluentValidation;

namespace ApecShield.Application.Features.Overrides;

internal sealed class SaveTestOverrideRequestValidator : RequestValidator<SaveTestOverrideRequest>
{
    public SaveTestOverrideRequestValidator()
    {
        RuleFor(r => r.Reason).NotEmpty().MaximumLength(DomainLimits.Reason);
        RuleFor(r => r).Must(r => (r.StudentId is null) != (r.GroupId is null))
            .WithName("studentId").WithErrorCode("OVERRIDE_TARGET_INVALID");
        RuleFor(r => r.AvailableUntil).GreaterThan(r => r.AvailableFrom).WithErrorCode("OVERRIDE_WINDOW_INVALID")
            .When(r => r.AvailableFrom is not null && r.AvailableUntil is not null);
        RuleFor(r => r.DurationMinutes).InclusiveBetween(1, DomainLimits.MaxDurationMinutes).When(r => r.DurationMinutes is not null);
        RuleFor(r => r.ExtraAttempts).InclusiveBetween(1, TestOverride.MaxExtraAttempts).When(r => r.ExtraAttempts is not null);
        RuleFor(r => r).Must(r => r.AvailableFrom is not null || r.AvailableUntil is not null || r.DurationMinutes is not null
                || r.ExtraAttempts is not null)
            .WithName("durationMinutes").WithErrorCode("OVERRIDE_EMPTY");
    }
}
