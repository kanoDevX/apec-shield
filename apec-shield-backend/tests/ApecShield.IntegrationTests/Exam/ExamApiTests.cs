using System.Net;
using System.Text;
using System.Text.Json;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Exam;

/// <summary>Acceptance criteria of backend prompt 05 (exam engine, timing, anti-cheat).</summary>
public sealed class ExamApiTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    [Fact]
    public async Task ConcurrentStarts_CreateExactlyOneAttempt()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);

        var responses = await Task.WhenAll(Enumerable.Range(0, 4)
            .Select(_ => client.PostAsync($"/api/v1/me/tests/{testId}/attempts", new { })));

        responses.Count(r => r.StatusCode == HttpStatusCode.OK).ShouldBe(1);
        responses.Count(r => r.StatusCode == HttpStatusCode.Conflict).ShouldBe(3);
        await using var db = fixture.Database.AsSystem();
        (await db.Attempts.CountAsync(a => a.TestId == testId, TestContext.Current.CancellationToken)).ShouldBe(1);
        (await db.ViolationEvents.CountAsync(v => db.Attempts.Any(a => a.Id == v.AttemptId && a.TestId == testId),
            TestContext.Current.CancellationToken))
            .ShouldBe(0, "a double submit within seconds is not a second session");
        foreach (var response in responses)
        {
            response.Dispose();
        }
    }

    [Fact]
    public async Task AnswerAfterDeadline_Is409_AndAttemptIsAutoSubmittedWithinTenSeconds()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], configure: s => s with { DurationMinutes = 1 });
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        var option = (await ExamApiFixture.QuestionAsync(client, attemptId, 1)).GetProperty("options")[0].GetProperty("id").GetString();

        fixture.Time.Advance(TimeSpan.FromSeconds(60 + 6));
        using (var late = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
                   new { answer = new { type = "singleChoice", optionId = option } }))
        {
            late.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await ApiClient.JsonAsync(late)).GetProperty("code").GetString().ShouldBe("ATTEMPT_DEADLINE_PASSED");
        }

        // deadline + 6 s: one sweep (every 5 s, grace 5 s) closes it, i.e. ≤ 10 s after the deadline
        (await fixture.Sweeper.EnforceDeadlinesAsync(CancellationToken.None)).ShouldBeGreaterThanOrEqualTo(1);
        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Status.ShouldBe(AttemptStatus.AutoSubmittedTimeout);
        attempt.GradingStatus.ShouldNotBe(GradingStatus.NotGraded);
    }

    [Fact]
    public async Task DeadlineEnforcer_LeavesAttemptsWithinGraceAlone()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], configure: s => s with { DurationMinutes = 1 });
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        fixture.Time.Advance(TimeSpan.FromSeconds(60 + 3));
        await fixture.Sweeper.EnforceDeadlinesAsync(CancellationToken.None);

        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.InProgress);
        fixture.Time.Advance(TimeSpan.FromSeconds(3));
        await fixture.Sweeper.EnforceDeadlinesAsync(CancellationToken.None);
        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.AutoSubmittedTimeout);
    }

    [Fact]
    public async Task SecondHubConnection_TerminatesWithMultipleSessions()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        await using var first = fixture.Hub(client, attemptId, "tab-one");
        var terminated = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        first.On<JsonElement>("AttemptTerminated", m => terminated.TrySetResult(m.GetProperty("code").GetString()!));
        await first.StartAsync(TestContext.Current.CancellationToken);
        await HeartbeatAsync(first); // invocations run only after OnConnectedAsync completed

        await using var second = fixture.Hub(client, attemptId, "tab-two");
        await second.StartAsync(TestContext.Current.CancellationToken);

        (await terminated.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken))
            .ShouldBe(nameof(ViolationType.MultipleSessions));
        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Status.ShouldBe(AttemptStatus.TerminatedViolation);
        attempt.EndedReason.ShouldBe(nameof(ViolationType.MultipleSessions));
        attempt.CheatingSuspected.ShouldBeTrue();
    }

    [Fact]
    public async Task HubReconnectFromSameTab_IsNotASecondSession()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        await using var first = fixture.Hub(client, attemptId, "same-tab");
        await first.StartAsync(TestContext.Current.CancellationToken);
        await HeartbeatAsync(first);
        await using var again = fixture.Hub(client, attemptId, "same-tab");
        await again.StartAsync(TestContext.Current.CancellationToken);
        await HeartbeatAsync(again);

        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.InProgress);
    }

    [Fact]
    public async Task HubRejectsConnectionWithoutExamCookie()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        client.SetCookie("as_exam", $"{attemptId:N}.forged-token");

        await using var hub = fixture.Hub(client, attemptId, "tab");
        var closed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.Closed += _ =>
        {
            closed.TrySetResult();
            return Task.CompletedTask;
        };
        try
        {
            await hub.StartAsync(TestContext.Current.CancellationToken);
        }
        catch (Exception ex) when (ex is HttpRequestException or InvalidOperationException)
        {
            closed.TrySetResult();
        }

        await closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.InProgress);
    }

    [Fact]
    public async Task StoppedHeartbeats_EndAttemptAsConnectionLost()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        fixture.Time.Advance(TimeSpan.FromSeconds(18));
        await fixture.Sweeper.DetectLostConnectionsAsync(CancellationToken.None);
        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.InProgress);

        fixture.Time.Advance(TimeSpan.FromSeconds(3)); // 21 s without a heartbeat (timeout 20 s)
        await fixture.Sweeper.DetectLostConnectionsAsync(CancellationToken.None);

        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Status.ShouldBe(AttemptStatus.TerminatedConnectionLost);
        attempt.CheatingSuspected.ShouldBeFalse();
        (await fixture.ViolationsAsync(attemptId)).ShouldContain(v => v.Type == ViolationType.HeartbeatLost);
    }

    [Fact]
    public async Task BriefBlurIsLogged_TabHiddenTerminatesImmediately()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        var url = $"/api/v1/me/attempts/{attemptId}/violations";

        using (var blur = await client.PostAsync(url, new { type = "WindowBlur", durationMs = 800, details = "<b>alt-tab</b>" }))
        {
            blur.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(blur)).GetProperty("action").GetString().ShouldBe("Logged");
        }

        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.InProgress);

        using (var hidden = await client.PostAsync(url, new { type = "TabHidden" }))
        {
            (await ApiClient.JsonAsync(hidden)).GetProperty("action").GetString().ShouldBe("Terminated");
        }

        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Status.ShouldBe(AttemptStatus.TerminatedViolation);
        attempt.EndedReason.ShouldBe(nameof(ViolationType.TabHidden));
        var events = await fixture.ViolationsAsync(attemptId);
        events.Select(e => e.Type).ShouldBe([ViolationType.BriefFocusLoss, ViolationType.TabHidden]);
        events[0].DetailsJson!.ShouldNotContain("<b>");
    }

    [Fact]
    public async Task WarnThenTerminate_WarnsUntilWarningsRunOut()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], configure: s => s with
        {
            AntiCheat = AntiCheatSettings.Default with { ViolationMode = ViolationMode.WarnThenTerminate, MaxWarnings = 2 },
        });
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        var url = $"/api/v1/me/attempts/{attemptId}/violations";

        var actions = new List<string>();
        for (var i = 0; i < 3; i++)
        {
            using var response = await client.PostAsync(url, new { type = "FullscreenExit" });
            actions.Add((await ApiClient.JsonAsync(response)).GetProperty("action").GetString()!);
        }

        actions.ShouldBe(["Warned", "Warned", "Terminated"]);
    }

    [Fact]
    public async Task UnknownOrServerOnlyViolationTypes_AreRejected()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        foreach (var type in new[] { "Teleport", "MultipleSessions", "3" })
        {
            using var response = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/violations", new { type });
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, type);
        }

        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.InProgress);
    }

    [Fact]
    public async Task StudentPayloads_NeverContainCorrectnessData()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var questions = ExamQuestions.AllTypes();
        var testId = await fixture.SeedTestAsync([student.Id], questions);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        await using var db = fixture.Database.AsSystem();
        var realIds = await db.QuestionOptions.Where(o => db.Questions.Any(q => q.Id == o.QuestionId && q.TestId == testId))
            .Select(o => o.Id).ToListAsync(TestContext.Current.CancellationToken);
        var forbidden = new[]
        {
            ExamQuestions.Secret, "isCorrect", "answerKey", "accepted", "tolerance", "rubric", "explanation", "pairs",
            "pair-one", "pair-two", "9.81",
        };

        for (var position = 1; position <= questions.Count; position++)
        {
            using var response = await client.GetAsync($"/api/v1/me/attempts/{attemptId}/questions/{position}");
            var json = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, json);
            foreach (var word in forbidden)
            {
                json.ShouldNotContain(word, Case.Insensitive, $"position {position}: {json}");
            }

            foreach (var id in realIds)
            {
                json.ShouldNotContain(id.ToString(), Case.Insensitive);
            }
        }
    }

    [Fact]
    public async Task TotalTimeMs_EqualsSumOfVisits_AndCorrectAnswerIsGraded()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id],
            [ExamQuestions.SingleChoice("Q1", points: 4), ExamQuestions.SingleChoice("Q2", points: 6)],
            s => s with { ShuffleOptions = false });
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        var q1 = await ExamApiFixture.QuestionAsync(client, attemptId, 1);
        fixture.Time.Advance(TimeSpan.FromSeconds(3));
        await ExamApiFixture.QuestionAsync(client, attemptId, 2);
        fixture.Time.Advance(TimeSpan.FromSeconds(5));
        await ExamApiFixture.QuestionAsync(client, attemptId, 1);
        fixture.Time.Advance(TimeSpan.FromSeconds(2));
        var right = q1.GetProperty("options").EnumerateArray().Single(o => string.Equals(o.GetProperty("text").GetString(), "Right", StringComparison.Ordinal))
            .GetProperty("id").GetString();
        using (var save = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
                   new { answer = new { type = "singleChoice", optionId = right }, clientSentAt = fixture.Time.GetUtcNow() }))
        {
            save.StatusCode.ShouldBe(HttpStatusCode.OK, await save.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        using (var submit = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit"))
        {
            submit.StatusCode.ShouldBe(HttpStatusCode.OK);
            var result = await ApiClient.JsonAsync(submit);
            result.GetProperty("score").GetDecimal().ShouldBe(4m);
            result.GetProperty("maxScore").GetDecimal().ShouldBe(10m);
            client.Cookies.ShouldNotContainKey("as_exam");
        }

        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Status.ShouldBe(AttemptStatus.Submitted);
        var visits = await fixture.VisitsAsync(attemptId);
        visits.ShouldAllBe(v => v.LeftAt != null);
        foreach (var item in attempt.Questions)
        {
            var sum = visits.Where(v => v.QuestionId == item.QuestionId).Sum(v => v.DurationMs ?? 0);
            Math.Abs(item.TotalTimeMs - sum).ShouldBeLessThanOrEqualTo(50);
            Math.Abs(item.TotalTimeMs - 5000).ShouldBeLessThanOrEqualTo(50);
        }
    }

    [Fact]
    public async Task OptionIds_AreOpaqueAndDifferPerAttempt()
    {
        var (a, clientA) = await fixture.NewStudentAsync();
        var (b, clientB) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([a.Id, b.Id], configure: s => s with { ShuffleOptions = false });
        var idsA = (await ExamApiFixture.QuestionAsync(clientA, await ExamApiFixture.StartAsync(clientA, testId), 1))
            .GetProperty("options").EnumerateArray().Select(o => o.GetProperty("id").GetString()).ToList();
        var idsB = (await ExamApiFixture.QuestionAsync(clientB, await ExamApiFixture.StartAsync(clientB, testId), 1))
            .GetProperty("options").EnumerateArray().Select(o => o.GetProperty("id").GetString()).ToList();

        idsA.Intersect(idsB).ShouldBeEmpty();
    }

    [Fact]
    public async Task StudentCannotTouchAnotherStudentsAttempt()
    {
        var (a, clientA) = await fixture.NewStudentAsync();
        var (b, clientB) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([a.Id, b.Id]);
        var attemptId = await ExamApiFixture.StartAsync(clientA, testId);
        clientB.SetCookie("as_exam", clientA.Cookies["as_exam"]); // even with A's exam cookie

        var calls = new Func<Task<HttpResponseMessage>>[]
        {
            () => clientB.GetAsync($"/api/v1/me/attempts/{attemptId}/state"),
            () => clientB.GetAsync($"/api/v1/me/attempts/{attemptId}/questions/1"),
            () => clientB.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
                new { answer = new { type = "singleChoice", optionId = Guid.NewGuid() } }),
            () => clientB.PostAsync($"/api/v1/me/attempts/{attemptId}/violations", new { type = "TabHidden" }),
            () => clientB.PostAsync($"/api/v1/me/attempts/{attemptId}/submit"),
        };
        foreach (var call in calls)
        {
            using var response = await call();
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.InProgress);
        (await fixture.ViolationsAsync(attemptId)).ShouldBeEmpty();
    }

    [Fact]
    public async Task ExamCallsRequireTheExamCookie()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        client.SetCookie("as_exam", $"{attemptId:N}.not-the-token");

        using var response = await client.GetAsync($"/api/v1/me/attempts/{attemptId}/questions/1");
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        response.Headers.Contains("X-Server-Time").ShouldBeTrue();
    }

    [Fact]
    public async Task UnassignedTest_Is404_AndListShowsAvailable()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var foreign = await fixture.SeedTestAsync([]);
        var mine = await fixture.SeedTestAsync([student.Id]);

        using (var start = await client.PostAsync($"/api/v1/me/tests/{foreign}/attempts", new { }))
        {
            start.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        }

        using var list = await client.GetAsync("/api/v1/me/tests");
        var tests = (await ApiClient.JsonAsync(list)).EnumerateArray().ToList();
        tests.Select(t => t.GetProperty("id").GetGuid()).ShouldBe([mine]);
        tests[0].GetProperty("state").GetString().ShouldBe("Available");
    }

    [Fact]
    public async Task Beacon_RecordsPageUnload_OnlyFromSameOrigin()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        client.SendCsrfHeader = false; // sendBeacon cannot send headers

        using (var crossSite = await client.SendAsync(Beacon(attemptId, "cross-site")))
        {
            crossSite.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        }

        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.InProgress);
        using (var sameOrigin = await client.SendAsync(Beacon(attemptId, "same-origin")))
        {
            sameOrigin.StatusCode.ShouldBe(HttpStatusCode.NoContent);
        }

        (await fixture.AttemptAsync(attemptId)).EndedReason.ShouldBe(nameof(ViolationType.PageUnload));
    }

    private Task HeartbeatAsync(HubConnection hub) =>
        hub.InvokeAsync("Heartbeat", new { visible = true, focused = true, fullscreen = true, clientTime = fixture.Time.GetUtcNow() },
            TestContext.Current.CancellationToken);

    private static HttpRequestMessage Beacon(Guid attemptId, string fetchSite)
    {
        var request = new HttpRequestMessage(HttpMethod.Post, $"/api/v1/me/attempts/{attemptId}/beacon")
        {
            Content = new StringContent($$"""{"attemptId":"{{attemptId}}"}""", Encoding.UTF8, "text/plain"),
        };
        request.Headers.Add("Sec-Fetch-Site", fetchSite);
        return request;
    }
}
