using System.Net;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Notifications;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;
using ApecShield.Infrastructure.Notifications.Email;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.IntegrationTests.Platform;

/// <summary>
/// Backend prompt 16 acceptance criteria: new Terms force re-acceptance, minors need recorded guardian consent, one-click
/// unsubscribe (POST only), data requests with a deadline and a daily limit, and the public legal endpoints.
/// Own fixture: the Terms version is global.
/// </summary>
public sealed class LegalPrivacyTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task PublishingNewTerms_ForcesEveryoneToAcceptAgain()
    {
        var (_, student) = await fixture.NewStudentAsync();
        var admin = await fixture.AdminAsync();
        using (var draft = await admin.PutAsync("/api/v1/admin/legal/terms/2/en",
                   new { title = "Terms of use", body = "Use the platform **fairly**.\n\nOperator: {{College.LegalName}}" }))
        {
            draft.StatusCode.ShouldBe(HttpStatusCode.OK, await draft.Content.ReadAsStringAsync(Ct));
        }

        try
        {
            using (var publish = await admin.PostAsync("/api/v1/admin/legal/terms/2/publish"))
            {
                publish.StatusCode.ShouldBe(HttpStatusCode.OK, await publish.Content.ReadAsStringAsync(Ct));
            }

            using (var gated = await student.GetAsync("/api/v1/me/notifications"))
            {
                gated.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
                (await ApiClient.JsonAsync(gated)).GetProperty("code").GetString().ShouldBe("CONSENT_REQUIRED");
            }

            using (var anonymous = await fixture.NewClientAsync())
            {
                using var terms = await anonymous.GetAsync("/api/v1/legal/terms?lang=en");
                terms.StatusCode.ShouldBe(HttpStatusCode.OK);
                terms.Headers.CacheControl!.Public.ShouldBeTrue();
                var json = await ApiClient.JsonAsync(terms);
                json.GetProperty("version").GetInt32().ShouldBe(2);
                json.GetProperty("body").GetString()!.ShouldContain("<strong>fairly</strong>");

                using var versions = await anonymous.GetAsync("/api/v1/legal/terms/versions");
                (await versions.Content.ReadAsStringAsync(Ct)).ShouldContain("\"version\":2");
            }

            using (var accept = await student.PostAsync("/api/v1/me/consent", new { version = 2, language = "en", kind = "Terms" }))
            {
                accept.StatusCode.ShouldBe(HttpStatusCode.OK, await accept.Content.ReadAsStringAsync(Ct));
                (await ApiClient.JsonAsync(accept)).GetProperty("required").GetBoolean().ShouldBeFalse();
            }

            (await student.GetAsync("/api/v1/me/notifications")).StatusCode.ShouldBe(HttpStatusCode.OK);

            (await admin.PostAsync("/api/v1/me/consent", new { version = 2, language = "en", kind = "Terms" })).Dispose();
            using (var frozen = await admin.PutAsync("/api/v1/admin/legal/terms/2/en", new { title = "Changed", body = "Changed" }))
            {
                frozen.StatusCode.ShouldBe(HttpStatusCode.Conflict, "a published version is frozen");
            }

            await using var db = fixture.Database.AsSystem();
            (await db.AuditLogs.AnyAsync(l => l.Action == "LEGAL_DOCUMENT_PUBLISHED", Ct)).ShouldBeTrue();
        }
        finally
        {
            await ResetTermsAsync(admin);
        }
    }

    /// <summary>The Admin is gated by the new Terms too, so it accepts them before switching the requirement off again.</summary>
    private static async Task ResetTermsAsync(ApiClient admin)
    {
        (await admin.PostAsync("/api/v1/me/consent", new { version = 2, language = "en", kind = "Terms" })).Dispose();
        using var reset = await admin.PutAsync($"/api/v1/admin/settings/{SettingKeys.TermsVersion}", new { value = (string?)null });
        reset.StatusCode.ShouldBe(HttpStatusCode.OK, await reset.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Minor_CannotSignIn_UntilTheAdminRecordsGuardianConsent()
    {
        var minor = await fixture.CreateUserAsync("legal.minor", ApecShield.Application.Common.Abstractions.Roles.Student);
        var admin = await fixture.AdminAsync();
        using (var mark = await admin.PatchAsync($"/api/v1/admin/users/{minor.Id}",
                   new { fullName = "Minor Student", preferredLanguage = "ru", groupId = (Guid?)null, isMinor = true }))
        {
            mark.StatusCode.ShouldBe(HttpStatusCode.OK, await mark.Content.ReadAsStringAsync(Ct));
        }

        await LoginShouldBeBlockedAsync();
        var teacher = await fixture.TeacherAsync();
        (await teacher.GetAsync($"/api/v1/admin/guardian-consents/{minor.Id}")).StatusCode
            .ShouldBe(HttpStatusCode.Forbidden, "teachers never see guardian documents");
        using (var missing = await admin.GetAsync("/api/v1/admin/guardian-consents/missing"))
        {
            (await missing.Content.ReadAsStringAsync(Ct)).ShouldContain(minor.Id.ToString());
        }

        using (var record = await admin.PutAsync($"/api/v1/admin/guardian-consents/{minor.Id}", new { documentRef = "GC-2026-014" }))
        {
            record.StatusCode.ShouldBe(HttpStatusCode.OK, await record.Content.ReadAsStringAsync(Ct));
        }

        (await fixture.LoginAsync("legal.minor")).Dispose();

        using (var revoke = await admin.PostAsync($"/api/v1/admin/guardian-consents/{minor.Id}/revoke",
                   new { reason = "Withdrawn by the guardian" }))
        {
            revoke.StatusCode.ShouldBe(HttpStatusCode.OK, await revoke.Content.ReadAsStringAsync(Ct));
        }

        await LoginShouldBeBlockedAsync();

        await using var db = fixture.Database.AsSystem();
        var id = minor.Id.ToString();
        (await db.AuditLogs.CountAsync(l => l.Action == "GUARDIAN_CONSENT_RECORDED" && l.EntityId == id, Ct)).ShouldBe(1);
        (await db.AuditLogs.CountAsync(l => l.Action == "GUARDIAN_CONSENT_REVOKED" && l.EntityId == id, Ct)).ShouldBe(1);
        (await db.AuditLogs.CountAsync(l => l.Action == "LOGIN_BLOCKED_GUARDIAN_CONSENT", Ct)).ShouldBeGreaterThanOrEqualTo(2);
    }

    [Fact]
    public async Task Unsubscribe_GetOnlyConfirms_OneClickPostUnsubscribes_WithoutSignIn()
    {
        var (student, _) = await fixture.NewStudentAsync();
        string token;
        await using (var scope = fixture.Factory.Services.CreateAsyncScope())
        {
            token = scope.ServiceProvider.GetRequiredService<UnsubscribeTokens>()
                .Create(student.Id, UnsubscribeTokens.AllEvents, fixture.Time.GetUtcNow());
        }

        var url = $"/api/v1/email/unsubscribe?t={Uri.EscapeDataString(token)}";
        using var anonymous = await fixture.NewClientAsync();
        using (var page = await anonymous.GetAsync(url))
        {
            page.StatusCode.ShouldBe(HttpStatusCode.OK);
            page.Content.Headers.ContentType!.MediaType.ShouldBe("text/html");
        }

        (await DisabledEmailPreferencesAsync(student.Id)).ShouldBe(0, "mail scanners prefetch links: GET never unsubscribes");

        anonymous.SendCsrfHeader = false; // the mail client's one-click POST carries no CSRF token
        for (var i = 0; i < 2; i++)
        {
            using var post = await anonymous.PostAsync(url);
            post.StatusCode.ShouldBe(HttpStatusCode.OK, await post.Content.ReadAsStringAsync(Ct));
        }

        (await DisabledEmailPreferencesAsync(student.Id)).ShouldBe(NotificationTypes.All.Count);
        using (var forged = await anonymous.PostAsync("/api/v1/email/unsubscribe?t=forged.token"))
        {
            forged.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        await using var db = fixture.Database.AsSystem();
        (await db.AuditLogs.CountAsync(l => l.Action == "EMAIL_UNSUBSCRIBED" && l.EntityId == student.Id.ToString(), Ct))
            .ShouldBe(1, "idempotent: the second click changes nothing");
    }

    [Fact]
    public async Task DataRequest_HasADeadlineAndANote_ExplainsItself_AndIsLimitedToOneADay()
    {
        var (student, client) = await fixture.NewStudentAsync();
        using (var created = await client.PostAsync("/api/v1/me/data-requests", new { kind = "Export", note = "For my scholarship file" }))
        {
            created.StatusCode.ShouldBe(HttpStatusCode.OK, await created.Content.ReadAsStringAsync(Ct));
            var json = await ApiClient.JsonAsync(created);
            json.GetProperty("dueAt").GetDateTimeOffset().ShouldBeGreaterThan(fixture.Time.GetUtcNow().AddDays(9));
            json.GetProperty("requestNote").GetString().ShouldBe("For my scholarship file");
            json.GetProperty("explanation").GetString().ShouldNotBeNullOrWhiteSpace();
        }

        await using (var db = fixture.Database.AsSystem())
        {
            var request = await db.DataRequests.SingleAsync(r => r.UserId == student.Id, Ct);
            var admin = await fixture.AdminAsync();
            using var processed = await admin.PostAsync($"/api/v1/admin/data-requests/{request.Id}/process");
            processed.StatusCode.ShouldBe(HttpStatusCode.OK, await processed.Content.ReadAsStringAsync(Ct));
        }

        using var again = await client.PostAsync("/api/v1/me/data-requests", new { kind = "Erase" });
        again.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
        (await ApiClient.JsonAsync(again)).GetProperty("code").GetString().ShouldBe("DATA_REQUEST_RATE_LIMITED");
    }

    [Fact]
    public async Task PublicLegalEndpoints_AreAnonymousAndCacheable_AndTheAdminSeesMissingBusinessDetails()
    {
        using var anonymous = await fixture.NewClientAsync();
        using (var registry = await anonymous.GetAsync("/api/v1/legal/cookies/registry"))
        {
            registry.StatusCode.ShouldBe(HttpStatusCode.OK);
            registry.Headers.CacheControl!.Public.ShouldBeTrue();
            var json = await ApiClient.JsonAsync(registry);
            json.GetProperty("consentBannerRequired").GetBoolean().ShouldBeFalse();
            json.GetProperty("cookies").GetArrayLength().ShouldBeGreaterThanOrEqualTo(6);
        }

        using (var notices = await anonymous.GetAsync("/api/v1/legal/third-party"))
        {
            notices.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await notices.Content.ReadAsStringAsync(Ct)).ShouldContain("PDFsharp");
        }

        using (var about = await anonymous.GetAsync("/api/v1/about"))
        {
            about.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using (var unknown = await anonymous.GetAsync("/api/v1/legal/marketing"))
        {
            unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        var admin = await fixture.AdminAsync();
        using var overview = await admin.GetAsync("/api/v1/admin/overview");
        overview.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ApiClient.JsonAsync(overview)).GetProperty("missingBusinessDetails").GetArrayLength().ShouldBeGreaterThan(0,
            "the test database has no college details yet");
    }

    private async Task LoginShouldBeBlockedAsync()
    {
        using var client = await fixture.NewClientAsync();
        using var login = await client.PostAsync("/api/v1/auth/login", new { userName = "legal.minor", password = AuthPassword });
        login.StatusCode.ShouldBe(HttpStatusCode.Forbidden, await login.Content.ReadAsStringAsync(Ct));
        (await ApiClient.JsonAsync(login)).GetProperty("code").GetString().ShouldBe("GUARDIAN_CONSENT_REQUIRED");
    }

    private async Task<int> DisabledEmailPreferencesAsync(Guid userId)
    {
        await using var db = fixture.Database.AsSystem();
        return await db.NotificationPreferences.CountAsync(
            p => p.UserId == userId && p.Channel == NotificationChannel.Email && !p.Enabled, Ct);
    }

    private const string AuthPassword = ApecShield.IntegrationTests.Auth.AuthApiFixture.Password;
}
