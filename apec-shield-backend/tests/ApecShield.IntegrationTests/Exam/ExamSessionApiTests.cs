using System.Globalization;
using System.Net;
using ApecShield.Domain.Attempts;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Exam;

/// <summary>classroom sessions — PIN, lobby, "Start for everyone", pause, kick, late join.</summary>
public sealed class ExamSessionApiTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private static async Task<string?> CodeAsync(HttpResponseMessage response) =>
        (await ApiClient.JsonAsync(response)).GetProperty("code").GetString();

    private async Task<(Guid TestId, Guid SessionId, ApiClient Teacher)> SessionAsync(IEnumerable<Guid> students, int cutoff = 5)
    {
        var testId = await fixture.SeedTestAsync(students, configure: s => s with { DurationMinutes = 40 });
        var teacher = await fixture.TeacherAsync();
        using var created = await teacher.PostAsync($"/api/v1/tests/{testId}/sessions",
            new { room = "Lab 2", lateJoinCutoffMinutes = cutoff, requireSession = true });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync());
        return (testId, (await ApiClient.JsonAsync(created)).GetProperty("id").GetGuid(), teacher);
    }

    private static async Task<string> PinAsync(ApiClient teacher, Guid testId, Guid sessionId)
    {
        using var response = await teacher.GetAsync($"/api/v1/tests/{testId}/sessions/{sessionId}/pin");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await ApiClient.JsonAsync(response)).GetProperty("pin").GetString()!;
    }

    private static Task<HttpResponseMessage> JoinAsync(ApiClient student, string pin) =>
        student.PostAsync("/api/v1/me/sessions/join", new { pin });

    private static Task<HttpResponseMessage> TeacherAsync(ApiClient teacher, Guid testId, Guid sessionId, string action) =>
        teacher.PostAsync($"/api/v1/tests/{testId}/sessions/{sessionId}/{action}");

    [Fact]
    public async Task Pin_WrongAndOldAreRejected_CurrentAndPreviousAccepted()
    {
        var (a, clientA) = await fixture.NewStudentAsync();
        var (b, clientB) = await fixture.NewStudentAsync();
        var (c, clientC) = await fixture.NewStudentAsync();
        var (testId, sessionId, teacher) = await SessionAsync([a.Id, b.Id, c.Id]);
        var pin = await PinAsync(teacher, testId, sessionId);
        var wrong = ((int.Parse(pin, CultureInfo.InvariantCulture) + 1) % 1_000_000).ToString("D6", CultureInfo.InvariantCulture);

        using (var bad = await JoinAsync(clientA, wrong))
        {
            bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await CodeAsync(bad)).ShouldBe("SESSION_PIN_INVALID");
        }

        using (var current = await JoinAsync(clientA, pin))
        {
            current.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(current)).GetProperty("status").GetString().ShouldBe("Lobby");
        }

        fixture.Time.Advance(TimeSpan.FromSeconds(30));
        using (var previous = await JoinAsync(clientB, pin))
        {
            previous.StatusCode.ShouldBe(HttpStatusCode.OK, "the previous 30-second step is still accepted");
        }

        fixture.Time.Advance(TimeSpan.FromSeconds(60));
        using (var old = await JoinAsync(clientC, pin))
        {
            old.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }
    }

    [Fact]
    public async Task StartForEveryone_StartsTheLobbyTogether_AndTheStudentEntersWithItsOwnToken()
    {
        var (a, clientA) = await fixture.NewStudentAsync();
        var (b, clientB) = await fixture.NewStudentAsync();
        var (testId, sessionId, teacher) = await SessionAsync([a.Id, b.Id]);

        using (var direct = await clientA.PostAsync($"/api/v1/me/tests/{testId}/attempts", new { }))
        {
            (await CodeAsync(direct)).ShouldBe("SESSION_REQUIRED");
        }

        var pin = await PinAsync(teacher, testId, sessionId);
        (await JoinAsync(clientA, pin)).Dispose();
        (await JoinAsync(clientB, pin)).Dispose();
        using (var early = await clientA.PostAsync($"/api/v1/me/tests/{testId}/attempts", new { }))
        {
            (await CodeAsync(early)).ShouldBe("SESSION_NOT_STARTED");
        }

        var watch = System.Diagnostics.Stopwatch.StartNew();
        using (var start = await TeacherAsync(teacher, testId, sessionId, "start"))
        {
            start.StatusCode.ShouldBe(HttpStatusCode.OK, await start.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            (await ApiClient.JsonAsync(start)).GetProperty("started").GetInt32().ShouldBe(2);
        }

        watch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(1));
        await using (var db = fixture.Database.AsSystem())
        {
            var attempts = await db.Attempts.AsNoTracking().Where(x => x.ExamSessionId == sessionId)
                .ToListAsync(TestContext.Current.CancellationToken);
            attempts.Count.ShouldBe(2);
            attempts.Select(x => x.StartedAt).Distinct().Count().ShouldBe(1);
            attempts.ShouldAllBe(x => x.AwaitingEntry);
        }

        var attemptId = await ExamApiFixture.StartAsync(clientA, testId);
        await ExamApiFixture.QuestionAsync(clientA, attemptId, 1);
        (await fixture.AttemptAsync(attemptId)).AwaitingEntry.ShouldBeFalse();
    }

    [Fact]
    public async Task Pause_FreezesTheCountdownAndBlocksAnswers_ResumeRestoresIt()
    {
        var (a, clientA) = await fixture.NewStudentAsync();
        var (testId, sessionId, teacher) = await SessionAsync([a.Id]);
        (await JoinAsync(clientA, await PinAsync(teacher, testId, sessionId))).Dispose();
        (await TeacherAsync(teacher, testId, sessionId, "start")).Dispose();
        var attemptId = await ExamApiFixture.StartAsync(clientA, testId);
        var option = (await ExamApiFixture.QuestionAsync(clientA, attemptId, 1)).GetProperty("options")[0].GetProperty("id").GetString();
        var before = (await fixture.AttemptAsync(attemptId)).DeadlineAt;

        using (var pause = await TeacherAsync(teacher, testId, sessionId, "pause"))
        {
            pause.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(pause)).GetProperty("isPaused").GetBoolean().ShouldBeTrue();
        }

        using (var blocked = await clientA.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
                   new { answer = new { type = "singleChoice", optionId = option } }))
        {
            blocked.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await CodeAsync(blocked)).ShouldBe("ATTEMPT_PAUSED");
        }

        using (var violation = await clientA.PostAsync($"/api/v1/me/attempts/{attemptId}/violations", new { type = "TabHidden" }))
        {
            violation.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(violation)).GetProperty("action").GetString().ShouldBe("Logged", "nothing counts while paused");
        }

        fixture.Time.Advance(TimeSpan.FromMinutes(5));
        (await TeacherAsync(teacher, testId, sessionId, "resume")).Dispose();

        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Status.ShouldBe(AttemptStatus.InProgress);
        attempt.DeadlineAt.ShouldBe(before.AddMinutes(5), TimeSpan.FromSeconds(1));
        (await fixture.ViolationsAsync(attemptId)).ShouldBeEmpty();
        using var saved = await clientA.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
            new { answer = new { type = "singleChoice", optionId = option } });
        saved.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ApiClient.JsonAsync(saved)).TryGetProperty("feedback", out _).ShouldBeFalse("only practice answers get feedback");
    }

    [Fact]
    public async Task PauseReason_IsAudited_AndLimitedTo200Characters()
    {
        var (a, clientA) = await fixture.NewStudentAsync();
        var (testId, sessionId, teacher) = await SessionAsync([a.Id]);
        (await JoinAsync(clientA, await PinAsync(teacher, testId, sessionId))).Dispose();
        (await TeacherAsync(teacher, testId, sessionId, "start")).Dispose();
        var url = $"/api/v1/tests/{testId}/sessions/{sessionId}/pause";

        using (var tooLong = await teacher.PostAsync(url, new { reason = new string('x', 201) }))
        {
            tooLong.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            (await CodeAsync(tooLong)).ShouldBe("PAUSE_REASON_TOO_LONG");
        }

        using (var paused = await teacher.PostAsync(url, new { reason = "  Fire drill  " }))
        {
            paused.StatusCode.ShouldBe(HttpStatusCode.OK, await paused.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        await using var db = fixture.Database.AsSystem();
        var audit = await db.AuditLogs.SingleAsync(l => l.Action == "SESSION_PAUSED" && l.EntityId == sessionId.ToString(), TestContext.Current.CancellationToken);
        audit.DetailsJson.ShouldNotBeNull().ShouldContain("\"reason\":\"Fire drill\"");
    }

    [Fact]
    public async Task Kick_RemovesFromTheLobby_AndLateJoinEndsAtTheCutoff()
    {
        var (a, clientA) = await fixture.NewStudentAsync();
        var (b, clientB) = await fixture.NewStudentAsync();
        var (c, clientC) = await fixture.NewStudentAsync();
        var (testId, sessionId, teacher) = await SessionAsync([a.Id, b.Id, c.Id], cutoff: 2);
        (await JoinAsync(clientA, await PinAsync(teacher, testId, sessionId))).Dispose();

        using (var kick = await teacher.SendAsync(new HttpRequestMessage(HttpMethod.Delete,
                   $"/api/v1/tests/{testId}/sessions/{sessionId}/participants/{a.Id}")))
        {
            kick.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using (var again = await JoinAsync(clientA, await PinAsync(teacher, testId, sessionId)))
        {
            again.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
            (await CodeAsync(again)).ShouldBe("SESSION_KICKED");
        }

        (await TeacherAsync(teacher, testId, sessionId, "start")).Dispose();
        fixture.Time.Advance(TimeSpan.FromMinutes(1));
        using (var late = await JoinAsync(clientB, await PinAsync(teacher, testId, sessionId)))
        {
            late.StatusCode.ShouldBe(HttpStatusCode.OK, "within the late-join cutoff");
        }

        var lateAttempt = await ExamApiFixture.StartAsync(clientB, testId);
        var startedAt = await SessionStartAsync(sessionId);
        (await fixture.AttemptAsync(lateAttempt)).DeadlineAt.ShouldBe(startedAt.AddMinutes(40), TimeSpan.FromSeconds(1),
            "from-session-start mode: the late joiner ends with everyone else");

        fixture.Time.Advance(TimeSpan.FromMinutes(2));
        using var closed = await JoinAsync(clientC, await PinAsync(teacher, testId, sessionId));
        closed.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await CodeAsync(closed)).ShouldBe("SESSION_JOIN_CLOSED");
    }

    [Fact]
    public async Task Sessions_AreNotForPractice_AndForeignTeachersSeeNothing()
    {
        var (a, _) = await fixture.NewStudentAsync();
        var practice = await fixture.SeedTestAsync([a.Id], configure: s => s with { Kind = Domain.Tests.TestKind.Practice });
        var teacher = await fixture.TeacherAsync();
        using (var refused = await teacher.PostAsync($"/api/v1/tests/{practice}/sessions", new { room = "Lab 2" }))
        {
            refused.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await CodeAsync(refused)).ShouldBe("SESSION_NOT_FOR_PRACTICE");
        }

        var (testId, sessionId, _) = await SessionAsync([a.Id]);
        var other = await fixture.OtherTeacherAsync();
        using var foreign = await other.GetAsync($"/api/v1/tests/{testId}/sessions/{sessionId}/pin");
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    private async Task<DateTimeOffset> SessionStartAsync(Guid sessionId)
    {
        await using var db = fixture.Database.AsSystem();
        return (await db.ExamSessions.AsNoTracking().SingleAsync(s => s.Id == sessionId)).StartedAt!.Value;
    }
}
