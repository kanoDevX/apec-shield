using System.IO.Compression;
using System.Net;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Features.Settings;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Platform;

/// <summary>
/// Backend prompt 14, F19: consent with forced re-consent on a new privacy notice, data subject requests (one-time
/// export, erasure restricted where records must be kept) and the audit of views of another person's results.
/// Own fixture: the policy version is global.
/// </summary>
public sealed class ComplianceTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private const string TraceId = "4bf92f3577b34da6a3ce929d0e0e4736";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task NewPolicyVersion_ForcesReConsent_ButNeverInterruptsAnExam()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        var admin = await fixture.AdminAsync();
        await SaveNoticeAsync(admin, 1, "en");
        await SaveNoticeAsync(admin, 1, "ru");
        try
        {
            await SetPolicyVersionAsync(admin, "1");

            using (var gated = await client.GetAsync("/api/v1/me/notifications"))
            {
                gated.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
                (await ApiClient.JsonAsync(gated)).GetProperty("code").GetString().ShouldBe("CONSENT_REQUIRED");
            }

            using (var exam = await client.GetAsync($"/api/v1/me/attempts/{attemptId}/questions/1"))
            {
                exam.StatusCode.ShouldBe(HttpStatusCode.OK, "a running exam is exempt from the consent gate");
            }

            using (var anonymous = await fixture.NewClientAsync())
            using (var notice = await anonymous.GetAsync("/api/v1/legal/privacy?lang=ru"))
            {
                notice.StatusCode.ShouldBe(HttpStatusCode.OK);
                (await ApiClient.JsonAsync(notice)).GetProperty("version").GetInt32().ShouldBe(1);
            }

            using (var status = await client.GetAsync("/api/v1/me/consent"))
            {
                (await ApiClient.JsonAsync(status)).GetProperty("required").GetBoolean().ShouldBeTrue();
            }

            await AcceptAsync(client);

            using (var open = await client.GetAsync("/api/v1/me/notifications"))
            {
                open.StatusCode.ShouldBe(HttpStatusCode.OK);
            }

            // The Admin is gated like everyone else once a new notice is in force.
            await AcceptAsync(admin);
            using (var frozen = await admin.PutAsync("/api/v1/admin/legal/privacy/1/en", new { title = "Changed", body = "Changed text" }))
            {
                frozen.StatusCode.ShouldBe(HttpStatusCode.Conflict, "a version people consented to is frozen");
            }

            await using var db = fixture.Database.AsSystem();
            (await db.ConsentRecords.CountAsync(c => c.UserId == student.Id && c.PolicyVersion == 1, Ct)).ShouldBe(1);
            (await db.AuditLogs.CountAsync(l => l.Action == "CONSENT_ACCEPTED" && l.ActorId == student.Id, Ct)).ShouldBe(1);
        }
        finally
        {
            await SetPolicyVersionAsync(admin, null);
        }
    }

    [Fact]
    public async Task Export_IsDownloadableOnce_ByThePersonOnly_AndAudited()
    {
        var (_, client) = await fixture.NewStudentAsync();
        var (_, stranger) = await fixture.NewStudentAsync();
        var requestId = await RequestAsync(client, "Export");
        using (var twice = await client.PostAsync("/api/v1/me/data-requests", new { kind = "Export" }))
        {
            twice.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        }

        var admin = await fixture.AdminAsync();
        admin.Headers["traceparent"] = $"00-{TraceId}-00f067aa0ba902b7-01";
        string token;
        try
        {
            using var processed = await admin.PostAsync($"/api/v1/admin/data-requests/{requestId}/process");
            processed.StatusCode.ShouldBe(HttpStatusCode.OK, await processed.Content.ReadAsStringAsync(Ct));
            token = (await ApiClient.JsonAsync(processed)).GetProperty("downloadToken").GetString().ShouldNotBeNull();
        }
        finally
        {
            admin.Headers.Remove("traceparent");
        }

        using (var foreign = await stranger.GetAsync($"/api/v1/data-exports/{token}"))
        {
            foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using (var download = await client.GetAsync($"/api/v1/data-exports/{token}"))
        {
            download.StatusCode.ShouldBe(HttpStatusCode.OK);
            download.Content.Headers.ContentType!.MediaType.ShouldBe("application/zip");
            await using var zip = new ZipArchive(await download.Content.ReadAsStreamAsync(Ct));
            zip.Entries.Select(e => e.FullName).ShouldBe(["data.json", "summary.pdf", "README.txt"], ignoreOrder: true);
        }

        using (var again = await client.GetAsync($"/api/v1/data-exports/{token}"))
        {
            again.StatusCode.ShouldBe(HttpStatusCode.Conflict, "the link works once");
        }

        await fixture.DispatchOutboxAsync();
        (await ExamApiFixture.NotificationTypesAsync(client)).ShouldContain(NotificationTypes.DataRequestCompleted);

        await using var db = fixture.Database.AsSystem();
        var id = requestId.ToString();
        (await db.AuditLogs.CountAsync(l => l.EntityId == id && l.Action == "DATA_REQUEST_CREATED", Ct)).ShouldBe(1);
        (await db.AuditLogs.CountAsync(l => l.EntityId == id && l.Action == "DATA_REQUEST_PROCESSED", Ct)).ShouldBe(1);
        (await db.AuditLogs.CountAsync(l => l.EntityId == id && l.Action == "DATA_EXPORT_DOWNLOADED", Ct)).ShouldBe(1);
        var outbox = await db.OutboxMessages.Where(m => m.Type == NotificationTypes.DataRequestCompleted && m.PayloadJson.Contains(id))
            .SingleAsync(Ct);
        outbox.TraceParent.ShouldNotBeNull().ShouldContain(TraceId, Case.Sensitive, "the dispatch continues the request's trace");
        (await db.DataRequests.SingleAsync(r => r.Id == requestId, Ct)).ExportContent.ShouldBeNull("the file is gone after download");
    }

    [Fact]
    public async Task Erase_Anonymises_AndKeepsOfficialRecordsLinkedToTheAnonymousIdentity()
    {
        var admin = await fixture.AdminAsync();
        var (examinee, examineeClient) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([examinee.Id]);
        await ExamApiFixture.StartAsync(examineeClient, testId);
        var (newcomer, _) = await fixture.NewStudentAsync();

        var restricted = await EraseAsync(admin, examinee.Id);
        restricted.ShouldBe("Restricted");
        var completed = await EraseAsync(admin, newcomer.Id);
        completed.ShouldBe("Completed");

        await using var db = fixture.Database.AsSystem();
        var kept = await db.Users.AsNoTracking().SingleAsync(u => u.Id == examinee.Id, Ct);
        // Backend prompt 16 §6: the person is anonymised in every case; official records stay, linked to the anonymous identity.
        kept.AnonymisedAt.ShouldNotBeNull();
        kept.UserName.ShouldNotBe(examinee.UserName);
        kept.FullName.ShouldNotBe(examinee.FullName);
        (await db.Attempts.CountAsync(a => a.StudentId == examinee.Id, Ct)).ShouldBe(1, "the exam record is kept");
        (await db.DataRequests.SingleAsync(r => r.UserId == examinee.Id, Ct)).Note.ShouldNotBeNull().ShouldContain("Kept");
        var gone = await db.Users.AsNoTracking().SingleAsync(u => u.Id == newcomer.Id, Ct);
        gone.AnonymisedAt.ShouldNotBeNull();
        gone.UserName.ShouldNotBe(newcomer.UserName);
        gone.Email.ShouldBeNull();
    }

    [Fact]
    public async Task ViewingAnotherPersonsResult_IsAudited()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        using var view = await (await fixture.TeacherAsync()).GetAsync($"/api/v1/attempts/{attemptId}");
        view.StatusCode.ShouldBe(HttpStatusCode.OK, await view.Content.ReadAsStringAsync(Ct));

        await using var db = fixture.Database.AsSystem();
        (await db.AuditLogs.CountAsync(l => l.Action == "RESULT_VIEWED" && l.EntityId == attemptId.ToString()
            && l.ActorId == fixture.Teacher.Id, Ct)).ShouldBe(1);
    }

    private static async Task AcceptAsync(ApiClient client)
    {
        using (var stale = await client.PostAsync("/api/v1/me/consent", new { version = 2, language = "en" }))
        {
            stale.StatusCode.ShouldBe(HttpStatusCode.Conflict, "only the version in force can be accepted");
        }

        using var accept = await client.PostAsync("/api/v1/me/consent", new { version = 1, language = "ru" });
        accept.StatusCode.ShouldBe(HttpStatusCode.OK, await accept.Content.ReadAsStringAsync(Ct));
        (await ApiClient.JsonAsync(accept)).GetProperty("required").GetBoolean().ShouldBeFalse();
    }

    private static async Task<Guid> RequestAsync(ApiClient client, string kind)
    {
        using var response = await client.PostAsync("/api/v1/me/data-requests", new { kind });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return (await ApiClient.JsonAsync(response)).GetProperty("id").GetGuid();
    }

    private static async Task<string> EraseAsync(ApiClient admin, Guid userId)
    {
        using var created = await admin.PostAsync($"/api/v1/admin/users/{userId}/data-requests", new { kind = "Erase" });
        created.StatusCode.ShouldBe(HttpStatusCode.OK, await created.Content.ReadAsStringAsync(Ct));
        var id = (await ApiClient.JsonAsync(created)).GetProperty("id").GetGuid();
        using var processed = await admin.PostAsync($"/api/v1/admin/data-requests/{id}/process");
        processed.StatusCode.ShouldBe(HttpStatusCode.OK, await processed.Content.ReadAsStringAsync(Ct));
        return (await ApiClient.JsonAsync(processed)).GetProperty("request").GetProperty("status").GetString()!;
    }

    private static async Task SaveNoticeAsync(ApiClient admin, int version, string language)
    {
        using var response = await admin.PutAsync($"/api/v1/admin/legal/privacy/{version}/{language}",
            new { title = "Privacy notice", body = "<p>We process exam data to run examinations.</p><script>alert(1)</script>" });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        (await ApiClient.JsonAsync(response)).GetProperty("body").GetString()!.ShouldNotContain("<script", Case.Insensitive);
    }

    /// <summary>The Admin is gated too once a notice is in force, so it consents before changing the version back.</summary>
    private static async Task SetPolicyVersionAsync(ApiClient admin, string? version, bool consented = false)
    {
        using var response = await admin.PutAsync($"/api/v1/admin/settings/{SettingKeys.PrivacyPolicyVersion}", new { value = version });
        if (response.StatusCode == HttpStatusCode.Forbidden && !consented)
        {
            using var consent = await admin.PostAsync("/api/v1/me/consent", new { version = 1, language = "en" });
            consent.StatusCode.ShouldBe(HttpStatusCode.OK, await consent.Content.ReadAsStringAsync(Ct));
            await SetPolicyVersionAsync(admin, version, consented: true);
            return;
        }

        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
    }
}
