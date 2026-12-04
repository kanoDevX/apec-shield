using System.Net;
using ApecShield.Domain.Attempts;
using ApecShield.IntegrationTests.Auth;
using ApecShield.IntegrationTests.Infrastructure;
using ClosedXML.Excel;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Scenario;

/// <summary>
/// Backend prompt 09 §1, end-to-end: admin bootstrap → teacher (temporary password, TOTP) → group of 30 students →
/// module, test with 10 mixed questions, published → 30 students at once over HTTP + SignalR, 3 switch the tab and
/// 1 loses the connection → statuses → the teacher restores one, who resumes and submits → statistics and export.
/// </summary>
[Collection(SerialTestGroup.Name)]
public sealed class ExamScenarioTests(ExamScenarioFixture fixture) : IClassFixture<ExamScenarioFixture>
{
    private const int StudentCount = 30;
    private const string Reason = "Student's browser crashed, confirmed by the invigilator";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ExamDay_FromEmptyPlatformToStatistics()
    {
        using var admin = await BootstrapAdminAsync();
        using var teacher = await CreateTeacherAsync(admin);
        var students = await CreateStudentsAsync(admin);
        var groupId = await CreateGroupAsync(admin, students);
        var testId = await PrepareTestAsync(teacher, groupId);

        var attempts = await Task.WhenAll(students.Select((s, i) => RunStudentAsync(s, testId, BehaviourOf(i))));

        fixture.Time.Advance(TimeSpan.FromSeconds(21)); // default heartbeat timeout: 20 s
        await fixture.Sweeper.DetectLostConnectionsAsync(Ct);
        await AssertStatusesAsync(attempts, AttemptStatus.Submitted, 26, AttemptStatus.TerminatedViolation, 3);
        (await StatusOfAsync(attempts[3])).ShouldBe(AttemptStatus.TerminatedConnectionLost);

        await RestoreAndFinishAsync(teacher, students[0], testId, attempts[0]);
        await AssertStatusesAsync(attempts, AttemptStatus.Submitted, 27, AttemptStatus.TerminatedViolation, 2);

        await AssertStatisticsAsync(teacher, testId);
        await AssertExportAsync(teacher, testId);
        students.ForEach(s => s.Client.Dispose());
    }

    private static StudentBehaviour BehaviourOf(int index) => index switch
    {
        < 3 => StudentBehaviour.SwitchesTab,
        3 => StudentBehaviour.LosesConnection,
        _ => StudentBehaviour.Honest,
    };

    private async Task<ApiClient> BootstrapAdminAsync()
    {
        var admin = await fixture.NewClientAsync();
        using (var status = await admin.GetAsync("/api/v1/setup/status"))
        {
            (await ApiClient.JsonAsync(status)).GetProperty("setupRequired").GetBoolean().ShouldBeTrue();
        }

        using (var setup = await admin.PostAsync("/api/v1/setup/admin", new
               {
                   bootstrapSecret = ApecShieldApiFactory.BootstrapSecret,
                   userName = "admin",
                   fullName = "Platform Administrator",
                   password = AuthApiFixture.Password,
               }))
        {
            setup.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        using (var login = await admin.PostAsync("/api/v1/auth/login", new { userName = "admin", password = AuthApiFixture.Password }))
        {
            (await ApiClient.JsonAsync(login)).GetProperty("status").GetString().ShouldBe("MfaEnrollmentRequired");
        }

        await fixture.EnrollTotpAsync(admin);
        return admin;
    }

    private async Task<ApiClient> CreateTeacherAsync(ApiClient admin)
    {
        var temporary = await CreateUserAsync(admin, "Teacher", "Нурлан Ахметов", "akhmetov.nurlan");
        var teacher = await fixture.FirstLoginAsync("akhmetov.nurlan", temporary, "Tch-9q!Lm4#Wz7xR");
        using (var blocked = await teacher.GetAsync("/api/v1/modules"))
        {
            blocked.StatusCode.ShouldBe(HttpStatusCode.Forbidden, "a teacher without MFA has a limited session");
        }

        await fixture.EnrollTotpAsync(teacher);
        return teacher;
    }

    private async Task<List<ScenarioStudent>> CreateStudentsAsync(ApiClient admin)
    {
        var accounts = new List<(Guid Id, string UserName, string Temporary)>();
        for (var i = 1; i <= StudentCount; i++)
        {
            var userName = $"student.{i:00}";
            var temporary = await CreateUserAsync(admin, "Student", $"Студент {i:00}", userName);
            accounts.Add((await UserIdAsync(userName), userName, temporary));
        }

        var clients = await Task.WhenAll(accounts.Select((a, i) => fixture.FirstLoginAsync(a.UserName, a.Temporary, $"Kq7!vR2#mZ-{i:00}x")));
        return accounts.Select((a, i) => new ScenarioStudent(a.Id, a.UserName, clients[i])).ToList();
    }

    private static async Task<string> CreateUserAsync(ApiClient admin, string role, string fullName, string userName)
    {
        using var created = await admin.PostAsync("/api/v1/admin/users", new { role, fullName, userName, preferredLanguage = "ru" });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync(Ct));
        return (await ApiClient.JsonAsync(created)).GetProperty("temporaryPassword").GetString()!;
    }

    private async Task<Guid> UserIdAsync(string userName)
    {
        await using var db = fixture.Database.AsSystem();
        return await db.Users.Where(u => u.UserName == userName).Select(u => u.Id).SingleAsync(Ct);
    }

    private static async Task<string> CreateGroupAsync(ApiClient admin, List<ScenarioStudent> students)
    {
        using var created = await admin.PostAsync("/api/v1/admin/groups", new { name = "НГД-24-1", admissionYear = 2024 });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var groupId = (await ApiClient.JsonAsync(created)).GetProperty("id").GetString()!;

        using var members = await admin.PostAsync($"/api/v1/admin/groups/{groupId}/members", new { studentIds = students.Select(s => s.Id) });
        (await ApiClient.JsonAsync(members)).GetProperty("memberCount").GetInt32().ShouldBe(StudentCount);
        return groupId;
    }

    private async Task<Guid> PrepareTestAsync(ApiClient teacher, string groupId)
    {
        var moduleId = await CreatedIdAsync(await teacher.PostAsync("/api/v1/modules", new { subjectName = "Petroleum geology", code = "PG-101" }));
        await SucceedsAsync(await teacher.PostAsync($"/api/v1/modules/{moduleId}/students/add-group", new { groupId }));

        var now = fixture.Time.GetUtcNow();
        var testId = await CreatedIdAsync(await teacher.PostAsync($"/api/v1/modules/{moduleId}/tests", new
        {
            title = "Midterm exam",
            availableFrom = now.AddMinutes(-5),
            availableUntil = now.AddHours(3),
            durationMinutes = 45,
            language = "ru",
        }));
        await SucceedsAsync(await teacher.PostAsync($"/api/v1/tests/{testId}/questions/bulk", new { questions = ScenarioQuestions.Bodies }));
        await SucceedsAsync(await teacher.PostAsync($"/api/v1/tests/{testId}/publish"));
        return Guid.Parse(testId);
    }

    private async Task<Guid> RunStudentAsync(ScenarioStudent student, Guid testId, StudentBehaviour behaviour)
    {
        var client = student.Client;
        using var started = await client.PostAsync($"/api/v1/me/tests/{testId}/attempts", new { });
        started.StatusCode.ShouldBe(HttpStatusCode.OK, await started.Content.ReadAsStringAsync(Ct));
        var attemptId = (await ApiClient.JsonAsync(started)).GetProperty("attemptId").GetGuid();

        if (behaviour == StudentBehaviour.LosesConnection)
        {
            await AnswerAsync(client, attemptId, 5);
            return attemptId;
        }

        await using var hub = fixture.Hub(client, attemptId, $"tab-{student.UserName}");
        await hub.StartAsync(Ct);
        await HeartbeatAsync(hub);
        if (behaviour == StudentBehaviour.SwitchesTab)
        {
            await AnswerAsync(client, attemptId, 3);
            using var hidden = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/violations", new { type = "TabHidden" });
            (await ApiClient.JsonAsync(hidden)).GetProperty("action").GetString().ShouldBe("Terminated");
            return attemptId;
        }

        await AnswerAsync(client, attemptId, ScenarioQuestions.Count);
        await HeartbeatAsync(hub);
        await SubmitAsync(client, attemptId, expectedScore: ScenarioQuestions.Count);
        return attemptId;
    }

    private async Task AnswerAsync(ApiClient client, Guid attemptId, int count)
    {
        for (var position = 1; position <= count; position++)
        {
            using var served = await client.GetAsync($"/api/v1/me/attempts/{attemptId}/questions/{position}");
            served.StatusCode.ShouldBe(HttpStatusCode.OK, await served.Content.ReadAsStringAsync(Ct));
            var answer = ScenarioQuestions.CorrectAnswer(await ApiClient.JsonAsync(served));
            using var saved = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/{position}/answer",
                new { answer, clientSentAt = fixture.Time.GetUtcNow() });
            saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync(Ct));
        }
    }

    private static async Task SubmitAsync(ApiClient client, Guid attemptId, decimal expectedScore)
    {
        using var submit = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit");
        submit.StatusCode.ShouldBe(HttpStatusCode.OK, await submit.Content.ReadAsStringAsync(Ct));
        (await ApiClient.JsonAsync(submit)).GetProperty("score").GetDecimal().ShouldBe(expectedScore);
    }

    private Task HeartbeatAsync(HubConnection hub) =>
        hub.InvokeAsync("Heartbeat", new { visible = true, focused = true, fullscreen = true, clientTime = fixture.Time.GetUtcNow() }, Ct);

    private async Task RestoreAndFinishAsync(ApiClient teacher, ScenarioStudent student, Guid testId, Guid attemptId)
    {
        await SucceedsAsync(await teacher.PostAsync("/api/v1/auth/refresh"));
        using (var restore = await teacher.PostAsync($"/api/v1/attempts/{attemptId}/restore",
                   new { mode = "ResumeSameAttempt", extraMinutes = 0, reason = Reason }))
        {
            restore.StatusCode.ShouldBe(HttpStatusCode.OK, await restore.Content.ReadAsStringAsync(Ct));
            (await ApiClient.JsonAsync(restore)).GetProperty("status").GetString().ShouldBe("ResumeAllowed");
        }

        using (var resume = await student.Client.PostAsync($"/api/v1/me/tests/{testId}/attempts", new { }))
        {
            resume.StatusCode.ShouldBe(HttpStatusCode.OK, await resume.Content.ReadAsStringAsync(Ct));
            var session = await ApiClient.JsonAsync(resume);
            session.GetProperty("attemptId").GetGuid().ShouldBe(attemptId);
            session.GetProperty("resumed").GetBoolean().ShouldBeTrue();
        }

        await AnswerAsync(student.Client, attemptId, ScenarioQuestions.Count);
        await SubmitAsync(student.Client, attemptId, expectedScore: ScenarioQuestions.Count);
    }

    private async Task AssertStatusesAsync(Guid[] attempts, AttemptStatus first, int firstCount, AttemptStatus second, int secondCount)
    {
        await using var db = fixture.Database.AsSystem();
        var rows = await db.Attempts.AsNoTracking().Where(a => attempts.Contains(a.Id)).ToListAsync(Ct);
        rows.Count.ShouldBe(StudentCount);
        rows.Count(a => a.Status == first).ShouldBe(firstCount);
        rows.Count(a => a.Status == second).ShouldBe(secondCount);
        rows.Where(a => a.Status == AttemptStatus.TerminatedViolation).ShouldAllBe(a => a.CheatingSuspected);
        rows.Single(a => a.Status == AttemptStatus.TerminatedConnectionLost).CheatingSuspected.ShouldBeFalse(
            "a lost connection is a network problem until a teacher decides otherwise");
    }

    private async Task<AttemptStatus> StatusOfAsync(Guid attemptId)
    {
        await using var db = fixture.Database.AsSystem();
        return await db.Attempts.Where(a => a.Id == attemptId).Select(a => a.Status).SingleAsync(Ct);
    }

    private static async Task AssertStatisticsAsync(ApiClient teacher, Guid testId)
    {
        using var response = await teacher.GetAsync($"/api/v1/tests/{testId}/statistics");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var stats = await ApiClient.JsonAsync(response);
        stats.GetProperty("assigned").GetInt32().ShouldBe(StudentCount);
        stats.GetProperty("started").GetInt32().ShouldBe(StudentCount);
        stats.GetProperty("completed").GetInt32().ShouldBe(27);
        stats.GetProperty("terminated").GetInt32().ShouldBe(3);

        // 27 × 100 %, 2 × 30 % (tab switch after 3 answers), 1 × 50 % (connection lost after 5 answers)
        var scores = stats.GetProperty("scores");
        scores.GetProperty("count").GetInt32().ShouldBe(StudentCount);
        scores.GetProperty("mean").GetDecimal().ShouldBe(93.67m, 0.01m);
        scores.GetProperty("min").GetDecimal().ShouldBe(30m);
        scores.GetProperty("max").GetDecimal().ShouldBe(100m);
        stats.GetProperty("histogram").EnumerateArray().Sum(b => b.GetProperty("count").GetInt32()).ShouldBe(StudentCount);
        stats.GetProperty("items").GetArrayLength().ShouldBe(ScenarioQuestions.Count);
    }

    private static async Task AssertExportAsync(ApiClient teacher, Guid testId)
    {
        using var xlsx = await teacher.GetAsync($"/api/v1/tests/{testId}/export?format=xlsx&lang=en");
        xlsx.StatusCode.ShouldBe(HttpStatusCode.OK);
        await using var stream = new MemoryStream(await xlsx.Content.ReadAsByteArrayAsync(Ct));
        using var workbook = new XLWorkbook(stream);
        var results = workbook.Worksheet(1);
        results.LastRowUsed()!.RowNumber().ShouldBe(StudentCount + 1, "a header and one row per student");
    }

    private static async Task<string> CreatedIdAsync(HttpResponseMessage response)
    {
        using (response)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Created, await response.Content.ReadAsStringAsync(Ct));
            return (await ApiClient.JsonAsync(response)).GetProperty("id").GetString()!;
        }
    }

    private static async Task SucceedsAsync(HttpResponseMessage response)
    {
        using (response)
        {
            response.IsSuccessStatusCode.ShouldBeTrue(
                $"{response.RequestMessage?.RequestUri}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync(Ct)}");
        }
    }
}
