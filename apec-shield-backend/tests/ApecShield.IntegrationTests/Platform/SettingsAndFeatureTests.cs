using System.Net;
using ApecShield.Application.Features.Settings;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Platform;

/// <summary>
/// system settings and feature flags are Admin-only, validated and audited with old/new values;
/// a disabled feature answers 403 FEATURE_DISABLED. Own fixture: flags are global.
/// </summary>
public sealed class SettingsAndFeatureTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Features_ListTheEnabledOnes_AiEssayAssistIsOffByDefault()
    {
        var enabled = await EnabledAsync(await fixture.TeacherAsync());

        enabled.ShouldContain(FeatureNames.ExamSessions);
        enabled.ShouldContain(FeatureNames.AiQuestionGeneration);
        enabled.ShouldNotContain(FeatureNames.AiEssayAssist);
        enabled.ShouldNotContain(FeatureNames.EmailNotifications);
    }

    [Fact]
    public async Task EmailTest_IsAdminOnly_AndReportsMissingSmtpConfiguration()
    {
        using (var teacher = await (await fixture.TeacherAsync()).PostAsync("/api/v1/admin/settings/email/test"))
        {
            teacher.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        using var response = await (await fixture.AdminAsync()).PostAsync("/api/v1/admin/settings/email/test");
        response.StatusCode.ShouldBe(HttpStatusCode.Conflict, await response.Content.ReadAsStringAsync(Ct));
        (await ApiClient.JsonAsync(response)).GetProperty("code").GetString().ShouldBe(IEmailTestService.NotConfiguredCode);
    }

    [Fact]
    public async Task DisabledFeature_Answers403FeatureDisabled_AndTheChangeIsAudited()
    {
        var (student, _) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var admin = await fixture.AdminAsync();
        var teacher = await fixture.TeacherAsync();
        try
        {
            await SetFeatureAsync(admin, FeatureNames.ExamSessions, false);

            using var blocked = await teacher.GetAsync($"/api/v1/tests/{testId}/sessions");
            blocked.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await ApiClient.JsonAsync(blocked)).GetProperty("code").GetString().ShouldBe(FeatureNames.DisabledCode);
            (await EnabledAsync(teacher)).ShouldNotContain(FeatureNames.ExamSessions);
        }
        finally
        {
            await SetFeatureAsync(admin, FeatureNames.ExamSessions, true);
        }

        using var open = await teacher.GetAsync($"/api/v1/tests/{testId}/sessions");
        open.StatusCode.ShouldBe(HttpStatusCode.OK);

        await using var db = fixture.Database.AsSystem();
        var audits = await db.AuditLogs.Where(l => l.Action == "FEATURE_FLAG_CHANGED" && l.EntityId == FeatureNames.ExamSessions)
            .OrderBy(l => l.Id).ToListAsync(Ct);
        audits.Count.ShouldBeGreaterThanOrEqualTo(2);
        audits[^2].DetailsJson.ShouldNotBeNull().ShouldContain("\"before\":true");
        audits[^2].DetailsJson.ShouldNotBeNull().ShouldContain("\"after\":false");
    }

    [Fact]
    public async Task AiSwitchOff_DisablesEveryAiEndpoint()
    {
        var admin = await fixture.AdminAsync();
        var teacher = await fixture.TeacherAsync();
        try
        {
            await SetSettingAsync(admin, SettingKeys.AiEnabled, "false");

            using var job = await teacher.GetAsync($"/api/v1/ai/jobs/{Guid.NewGuid()}");
            job.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await ApiClient.JsonAsync(job)).GetProperty("code").GetString().ShouldBe(FeatureNames.DisabledCode);
            (await EnabledAsync(teacher)).ShouldNotContain(FeatureNames.AiQuestionGeneration);
        }
        finally
        {
            await SetSettingAsync(admin, SettingKeys.AiEnabled, null);
        }

        using var back = await teacher.GetAsync($"/api/v1/ai/jobs/{Guid.NewGuid()}");
        back.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Settings_AreValidated_Audited_AndPublicDetailsAreAnonymous()
    {
        var admin = await fixture.AdminAsync();
        using (var bad = await admin.PutAsync($"/api/v1/admin/settings/{SettingKeys.RetentionNotificationDays}", new { value = "2" }))
        {
            bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        using (var unknown = await admin.PutAsync("/api/v1/admin/settings/No.Such.Key", new { value = "1" }))
        {
            unknown.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using (var teacherTry = await (await fixture.TeacherAsync()).GetAsync("/api/v1/admin/settings"))
        {
            teacherTry.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        await SetSettingAsync(admin, SettingKeys.CollegeName, "APEC Petrotechnic Higher College");
        using var anonymous = await fixture.NewClientAsync();
        using var about = await anonymous.GetAsync("/api/v1/about");
        about.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ApiClient.JsonAsync(about)).GetProperty("collegeName").GetString().ShouldBe("APEC Petrotechnic Higher College");

        await using var db = fixture.Database.AsSystem();
        var audit = await db.AuditLogs.Where(l => l.Action == "SETTING_CHANGED" && l.EntityId == SettingKeys.CollegeName)
            .OrderByDescending(l => l.Id).FirstAsync(Ct);
        audit.DetailsJson.ShouldNotBeNull().ShouldContain("APEC Petrotechnic Higher College");
        audit.ActorId.ShouldNotBeNull();
    }

    private static async Task<IReadOnlyList<string>> EnabledAsync(ApiClient client)
    {
        using var response = await client.GetAsync("/api/v1/features");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return [.. (await ApiClient.JsonAsync(response)).GetProperty("enabled").EnumerateArray().Select(e => e.GetString()!)];
    }

    private static async Task SetFeatureAsync(ApiClient admin, string name, bool enabled)
    {
        using var response = await admin.PutAsync($"/api/v1/admin/features/{name}", new { enabled });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
    }

    private static async Task SetSettingAsync(ApiClient admin, string key, string? value)
    {
        using var response = await admin.PutAsync($"/api/v1/admin/settings/{key}", new { value });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
    }
}
