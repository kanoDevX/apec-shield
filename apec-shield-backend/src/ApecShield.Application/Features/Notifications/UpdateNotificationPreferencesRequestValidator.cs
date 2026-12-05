using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Common.Validation;
using FluentValidation;

namespace ApecShield.Application.Features.Notifications;

internal sealed class UpdateNotificationPreferencesRequestValidator : RequestValidator<UpdateNotificationPreferencesRequest>
{
    public UpdateNotificationPreferencesRequestValidator()
    {
        RuleFor(r => r.Preferences).NotNull()
            .Must(p => p.Count <= NotificationTypes.All.Count).WithErrorCode("NOTIFICATION_PREFERENCES_TOO_MANY")
            .Must(p => p.Select(x => x.EventType).Distinct(StringComparer.Ordinal).Count() == p.Count)
            .WithErrorCode("NOTIFICATION_PREFERENCES_DUPLICATE");
        RuleForEach(r => r.Preferences).ChildRules(p => p.RuleFor(x => x.EventType).NotEmpty()
            .Must(NotificationTypes.IsKnown).WithErrorCode("NOTIFICATION_TYPE_UNKNOWN"));
    }
}
