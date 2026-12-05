using ApecShield.Application.Common;
using ApecShield.Application.Common.Validation;
using ApecShield.Domain.Common;
using FluentValidation;

namespace ApecShield.Application.Features.Tests;

internal sealed class SaveTestRequestValidator : RequestValidator<SaveTestRequest>
{
    public SaveTestRequestValidator()
    {
        RuleFor(r => r.Title).NotEmpty().MaximumLength(DomainLimits.TestTitle);
        RuleFor(r => r.Description).MaximumLength(DomainLimits.Description);
        RuleFor(r => r.Instructions).MaximumLength(DomainLimits.Instructions);
        RuleFor(r => r.Language).Must(LanguageCodes.IsSupported).WithErrorCode("LANGUAGE_NOT_SUPPORTED");
        RuleFor(r => r.DurationMinutes).InclusiveBetween(1, DomainLimits.MaxDurationMinutes);
        RuleFor(r => r.AvailableUntil).GreaterThan(r => r.AvailableFrom).WithErrorCode("TEST_WINDOW_INVALID");
        RuleFor(r => r.MaxAttempts).InclusiveBetween(1, 10);
        RuleFor(r => r.QuestionsPerAttempt).InclusiveBetween(1, DomainLimits.MaxQuestionsPerTest).When(r => r.QuestionsPerAttempt is not null);
        RuleFor(r => r.PassingPercent).InclusiveBetween(0, 100);
        RuleFor(r => r.NavigationMode).IsInEnum();
        RuleFor(r => r.ResultVisibility).IsInEnum();
        RuleFor(r => r.Kind).IsInEnum();
        RuleFor(r => r.AppealWindowDays).InclusiveBetween(0, DomainLimits.MaxAppealWindowDays).WithErrorCode("TEST_APPEAL_WINDOW_INVALID");
        RuleFor(r => r.AllowedNetworkIds).Must(n => n is null || (n.Count <= DomainLimits.MaxNetworksPerTest && !n.Contains(Guid.Empty)))
            .WithErrorCode("TEST_NETWORKS_INVALID");
        RuleFor(r => r).Must(r => r.Kind != Domain.Tests.TestKind.Practice || (!r.RequireSession && (r.AllowedNetworkIds?.Count ?? 0) == 0))
            .WithName("kind").WithErrorCode(Domain.Tests.Test.PracticeRestrictionCode);
        RuleFor(r => r.AccessCode!).Length(4, 32).Matches("^[A-Za-z0-9-]+$").WithErrorCode("ACCESS_CODE_FORMAT")
            .When(r => r.AccessCode is not null);
        RuleFor(r => r.AntiCheat!).ChildRules(anti =>
        {
            anti.RuleFor(a => a.ViolationMode).IsInEnum();
            anti.RuleFor(a => a.MaxWarnings).InclusiveBetween(0, 10);
            anti.RuleFor(a => a.BlurToleranceMs).InclusiveBetween(0, 10_000);
            anti.RuleFor(a => a.HeartbeatTimeoutSeconds).InclusiveBetween(10, 120);
        }).When(r => r.AntiCheat is not null);
    }
}
