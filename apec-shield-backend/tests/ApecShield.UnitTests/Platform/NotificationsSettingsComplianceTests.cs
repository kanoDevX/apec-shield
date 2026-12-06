using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Common;
using ApecShield.Domain.Compliance;
using ApecShield.Domain.Notifications;
using ApecShield.Infrastructure.Notifications.Email;
using ApecShield.Infrastructure.Settings;

namespace ApecShield.UnitTests.Platform;

/// <summary>Domain rules of backend prompt 14: outbox retries, one-time exports, setting validation and e-mail templates.</summary>
public sealed class NotificationsSettingsComplianceTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 5, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Outbox_BacksOffExponentially_CapsAtAnHour_AndDeadLettersAfterTenFailures()
    {
        var message = OutboxMessage.Create(NotificationTypes.GradesPublished, "{}", Now);
        message.IsPending.ShouldBeTrue();
        message.NextAttemptAt.ShouldBe(Now);

        message.Fail("SMTP down", Now);
        message.NextAttemptAt.ShouldBe(Now.AddSeconds(2));
        message.Fail("SMTP down", Now);
        message.NextAttemptAt.ShouldBe(Now.AddSeconds(4));

        for (var i = 2; i < OutboxMessage.MaxAttempts - 1; i++)
        {
            message.Fail("SMTP down", Now);
        }

        message.Attempts.ShouldBe(OutboxMessage.MaxAttempts - 1);
        (message.NextAttemptAt - Now).ShouldBeLessThanOrEqualTo(TimeSpan.FromHours(1));
        message.IsPending.ShouldBeTrue();

        message.Fail(new string('x', 2000), Now);
        message.DeadLetteredAt.ShouldBe(Now);
        message.IsPending.ShouldBeFalse();
        message.LastError!.Length.ShouldBe(DomainLimits.OutboxError);
    }

    [Fact]
    public void Outbox_Processed_IsNoLongerPending()
    {
        var message = OutboxMessage.Create(NotificationTypes.TestOpened, "{}", Now, "00-0af7651916cd43dd8448eb211c80319c-b7ad6b7169203331-01");
        message.Fail("transient", Now);
        message.MarkProcessed(Now.AddMinutes(1));
        message.IsPending.ShouldBeFalse();
        message.LastError.ShouldBeNull();
        message.TraceParent.ShouldStartWith("00-0af7651916cd43dd");
    }

    [Fact]
    public void DataExport_CanBeDownloadedOnce_WithinItsLifetime()
    {
        var once = DataRequest.Create(Guid.NewGuid(), DataRequestKind.Export, Guid.NewGuid(), Now);
        once.CompleteExport([1, 2, 3], "hash", Guid.NewGuid(), Now);
        once.Status.ShouldBe(DataRequestStatus.Completed);
        once.DownloadExpiresAt.ShouldBe(Now + DataRequest.DownloadLifetime);

        once.TakeDownload(Now.AddHours(1)).ShouldBe([1, 2, 3]);
        once.TakeDownload(Now.AddHours(1)).ShouldBeNull("the link is single-use");

        var late = DataRequest.Create(Guid.NewGuid(), DataRequestKind.Export, Guid.NewGuid(), Now);
        late.CompleteExport([1], "hash2", Guid.NewGuid(), Now);
        late.TakeDownload(Now + DataRequest.DownloadLifetime).ShouldBeNull("expired after 24 hours");
    }

    [Theory]
    [InlineData(SettingKeys.RetentionNotificationDays, " 30 ", null, "30")]
    [InlineData(SettingKeys.RetentionNotificationDays, "3", SettingValues.OutOfRangeCode, "3")]
    [InlineData(SettingKeys.RetentionNotificationDays, "thirty", SettingValues.InvalidCode, "thirty")]
    [InlineData(SettingKeys.AiEnabled, "FALSE", null, "false")]
    [InlineData(SettingKeys.AiEnabled, "no", SettingValues.InvalidCode, "no")]
    [InlineData(SettingKeys.CollegeName, "Line\u0007break", SettingValues.InvalidCode, "Line\u0007break")]
    public void SettingValues_AreTypedAndRangeChecked(string key, string value, string? error, string normalized)
    {
        var definition = SettingKeys.Find(key).ShouldNotBeNull();

        SettingValues.Normalize(definition, value, out var result).ShouldBe(error);
        result.ShouldBe(normalized);
    }

    [Fact]
    public void FeatureDefaults_KeepAiEssayAssistAndEmailOff()
    {
        FeatureNames.Defaults[FeatureNames.AiEssayAssist].ShouldBeFalse();
        FeatureNames.Defaults[FeatureNames.EmailNotifications].ShouldBeFalse();
        FeatureNames.Defaults[FeatureNames.ExamSessions].ShouldBeTrue();
        FeatureNames.Defaults[FeatureNames.AiQuestionGeneration].ShouldBeTrue();
    }

    [Theory]
    [InlineData(ContentLanguage.En)]
    [InlineData(ContentLanguage.Ru)]
    [InlineData(ContentLanguage.Kk)]
    public void EmailTemplates_ExistForEveryType_InEveryLanguage_WithoutTracking(ContentLanguage language)
    {
        foreach (var type in NotificationTypes.All)
        {
            var footer = new EmailFooter("College LLP · BIN 123456789012", "https://exam.example.test/profile/notifications",
                "https://exam.example.test/api/v1/email/unsubscribe?t=abc", "mailto:support@example.test?subject=unsubscribe");
            var mail = EmailTemplates.Render(type, language, "student@example.test", "College <b>", "https://exam.example.test", footer);

            mail.Subject.ShouldStartWith("College <b>: ");
            mail.Text.ShouldContain("https://exam.example.test");
            mail.Html.ShouldStartWith("<!DOCTYPE html>");
            mail.Html.ShouldNotContain("College <b>", Case.Sensitive, "nothing unencoded reaches the HTML part");
            mail.Html.ShouldNotContain("<img", Case.Insensitive, "no tracking pixels");
            mail.Html.ShouldNotContain("utm_", Case.Insensitive);
            mail.Text.ShouldContain("BIN 123456789012", Case.Sensitive, "business details in every footer (spec §14 #16)");
            mail.Html.ShouldContain("https://exam.example.test/profile/notifications");
            if (EmailTemplates.IsTransactional(type))
            {
                mail.Headers.ShouldNotBeNull().ShouldNotContainKey(EmailTemplates.ListUnsubscribe);
                mail.Html.ShouldNotContain("unsubscribe?t=", Case.Sensitive, "transactional mails only link to the settings");
            }
            else
            {
                mail.Headers.ShouldNotBeNull()[EmailTemplates.ListUnsubscribe]
                    .ShouldBe("<https://exam.example.test/api/v1/email/unsubscribe?t=abc>, <mailto:support@example.test?subject=unsubscribe>");
                mail.Headers[EmailTemplates.ListUnsubscribePost].ShouldBe("List-Unsubscribe=One-Click");
                mail.Html.ShouldContain("unsubscribe?t=abc");
            }
        }
    }
}
