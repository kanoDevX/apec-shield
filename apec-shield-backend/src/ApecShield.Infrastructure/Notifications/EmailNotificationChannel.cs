using ApecShield.Application.Common.Options;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Notifications;
using ApecShield.Infrastructure.Notifications.Email;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Settings;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Notifications;

/// <summary>
/// Optional e-mail delivery: only when the <c>EmailNotifications</c> flag and the <c>Email.Enabled</c> setting are on and
/// SMTP is configured, to users who opted in and have an address. Each sent mail is recorded, so a message dispatched again
/// is not mailed again.
/// </summary>
internal sealed class EmailNotificationChannel(
    ApecShieldDbContext db,
    IFeatureFlagService features,
    ISystemSettings settings,
    IEmailSender sender,
    UnsubscribeTokens unsubscribeTokens,
    IOptions<CollegeOptions> college,
    TimeProvider time) : INotificationChannel
{
    public NotificationChannel Kind => NotificationChannel.Email;

    public async Task DeliverAsync(OutboxMessage message, IReadOnlyDictionary<string, string> payload,
        IReadOnlyList<NotificationRecipient> recipients, CancellationToken cancellationToken)
    {
        var wanted = recipients.Where(r => r.EmailEnabled && !string.IsNullOrWhiteSpace(r.Email)).ToList();
        if (wanted.Count == 0 || !sender.IsConfigured || !await settings.GetBoolAsync(SettingKeys.EmailEnabled, cancellationToken)
            || !await features.IsEnabledAsync(FeatureNames.EmailNotifications, cancellationToken))
        {
            return;
        }

        var sent = await db.NotificationDeliveries
            .Where(d => d.MessageId == message.Id && d.Channel == NotificationChannel.Email).Select(d => d.UserId)
            .ToListAsync(cancellationToken);
        var collegeName = await settings.CollegeNameAsync(college.Value, cancellationToken);
        var business = await BusinessDetailsAsync(collegeName, cancellationToken);
        var support = await settings.GetAsync(SettingKeys.CollegeSupportEmail, cancellationToken);
        var platform = college.Value.PlatformUrl.TrimEnd('/');
        foreach (var recipient in wanted.Where(r => !sent.Contains(r.UserId)))
        {
            var token = Uri.EscapeDataString(unsubscribeTokens.Create(recipient.UserId, message.Type, time.GetUtcNow()));
            var footer = new EmailFooter(business, $"{platform}/profile/notifications", $"{platform}/api/v1/email/unsubscribe?t={token}",
                support.Length > 0 ? $"mailto:{support}?subject=unsubscribe" : null);
            await sender.SendAsync(EmailTemplates.Render(message.Type, recipient.Language, recipient.Email!, collegeName,
                college.Value.PlatformUrl, footer), cancellationToken);
            db.NotificationDeliveries.Add(NotificationDelivery.Create(message.Id, recipient.UserId, NotificationChannel.Email, time.GetUtcNow()));
            await db.SaveChangesAsync(cancellationToken);
            Observability.ApecTelemetry.NotificationsDelivered.Add(1, new KeyValuePair<string, object?>("channel", "Email"));
        }
    }

    /// <summary>One line of the college's business details as configured by the Admin (nothing invented when empty).</summary>
    private async Task<string> BusinessDetailsAsync(string collegeName, CancellationToken cancellationToken)
    {
        var legalName = await settings.GetAsync(SettingKeys.CollegeLegalName, cancellationToken);
        var parts = new[]
        {
            legalName.Length > 0 ? legalName : collegeName,
            await settings.GetAsync(SettingKeys.CollegeAddress, cancellationToken),
            await settings.GetAsync(SettingKeys.CollegeBin, cancellationToken) is { Length: > 0 } bin ? $"BIN {bin}" : string.Empty,
            await settings.GetAsync(SettingKeys.CollegeContactEmail, cancellationToken),
        };
        return string.Join(" · ", parts.Where(p => p.Length > 0));
    }
}
