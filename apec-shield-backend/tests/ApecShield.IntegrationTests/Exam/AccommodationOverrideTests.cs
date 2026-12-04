using System.Net;
using ApecShield.IntegrationTests.Infrastructure;

namespace ApecShield.IntegrationTests.Exam;

/// <summary>BE12 F09: standing accommodations (Admin) and per-student / per-group overrides (teacher).</summary>
public sealed class AccommodationOverrideTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    [Fact]
    public async Task OneAndAHalfTimes_OnAFortyMinuteExam_GivesSixtyMinutes_AndIsLabelled()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], configure: s => s with { DurationMinutes = 40 });
        var admin = await fixture.AdminAsync();
        using (var saved = await admin.PutAsync($"/api/v1/admin/students/{student.Id}/accommodation",
                   new { timeMultiplier = 1.5m, note = "Medical certificate 12/2026" }))
        {
            saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        using (var eligibility = await client.GetAsync($"/api/v1/me/tests/{testId}/eligibility"))
        {
            (await ApiClient.JsonAsync(eligibility)).GetProperty("durationMinutes").GetInt32().ShouldBe(60);
        }

        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        var attempt = await fixture.AttemptAsync(attemptId);
        (attempt.DeadlineAt - attempt.StartedAt).ShouldBe(TimeSpan.FromMinutes(60));

        var teacher = await fixture.TeacherAsync();
        using var results = await teacher.GetAsync($"/api/v1/tests/{testId}/attempts");
        var row = (await ApiClient.JsonAsync(results)).GetProperty("rows").GetProperty("items")[0];
        row.GetProperty("adjustment").GetString().ShouldBe("+50 % time");
        fixture.Factory.Logs.Text().ShouldNotContain("Medical certificate");
    }

    [Fact]
    public async Task StudentOverride_BeatsGroupOverride()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], configure: s => s with { DurationMinutes = 40, MaxAttempts = 1 });
        var admin = await fixture.AdminAsync();
        Guid groupId;
        using (var group = await admin.PostAsync("/api/v1/admin/groups", new { name = $"NG-{Guid.NewGuid():N}"[..12], admissionYear = 2025 }))
        {
            group.StatusCode.ShouldBe(HttpStatusCode.Created, await group.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            groupId = (await ApiClient.JsonAsync(group)).GetProperty("id").GetGuid();
        }

        (await admin.PostAsync($"/api/v1/admin/groups/{groupId}/members", new { studentIds = new[] { student.Id } })).Dispose();
        var teacher = await fixture.TeacherAsync();
        using (var groupOverride = await teacher.PostAsync($"/api/v1/tests/{testId}/overrides",
                   new { reason = "Field trip", groupId, durationMinutes = 50, extraAttempts = 1 }))
        {
            groupOverride.StatusCode.ShouldBe(HttpStatusCode.Created,
                await groupOverride.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        using (var studentOverride = await teacher.PostAsync($"/api/v1/tests/{testId}/overrides",
                   new { reason = "Medical leave", studentId = student.Id, durationMinutes = 70 }))
        {
            studentOverride.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        using (var noReason = await teacher.PostAsync($"/api/v1/tests/{testId}/overrides",
                   new { reason = "", studentId = student.Id, durationMinutes = 70 }))
        {
            noReason.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        using (var terms = await teacher.GetAsync($"/api/v1/tests/{testId}/terms"))
        {
            var row = (await ApiClient.JsonAsync(terms))[0];
            row.GetProperty("durationMinutes").GetInt32().ShouldBe(70);
            row.GetProperty("maxAttempts").GetInt32().ShouldBe(2);
            row.GetProperty("adjustment").GetString().ShouldBe("override");
        }

        using var eligibility = await client.GetAsync($"/api/v1/me/tests/{testId}/eligibility");
        var body = await ApiClient.JsonAsync(eligibility);
        body.GetProperty("durationMinutes").GetInt32().ShouldBe(70);
        body.GetProperty("attemptsLeft").GetInt32().ShouldBe(2);
    }
}
