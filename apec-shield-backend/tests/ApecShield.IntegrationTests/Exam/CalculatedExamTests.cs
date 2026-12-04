using System.Globalization;
using System.Net;
using System.Text.Json;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.SignalR.Client;

namespace ApecShield.IntegrationTests.Exam;

/// <summary>Acceptance criteria of backend prompt 11 (calculated questions, per-question time limits).</summary>
public sealed class CalculatedExamTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private const string Formula = "0.0981 * rho * h";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    /// <summary>Wide ranges, so two attempts practically never draw the same pair (~10^-9).</summary>
    private static CalculatedKey Pressure() => new(
        [new CalculatedVariable("rho", 1, 1000, 0.01m, 2), new CalculatedVariable("h", 1000, 9000, 1, 0)],
        Formula, new CalculatedTolerance(ToleranceType.Absolute, 0.01m), AnswerDecimals: 2, Unit: "bar");

    private static QuestionContent PressureQuestion() =>
        new(QuestionType.Calculated, "Density {rho} g/cm3, depth {h} m. Pressure?", 2, AnswerKey: Pressure());

    private static Func<TestSettings, TestSettings> Linear => s => s with
    {
        NavigationMode = NavigationMode.Linear,
        AntiCheat = AntiCheatSettings.Default with { HeartbeatTimeoutSeconds = 120 },
    };

    [Fact]
    public async Task TwoStudents_GetDifferentValues_AndAreGradedAgainstTheirOwn()
    {
        var (a, clientA) = await fixture.NewStudentAsync();
        var (b, clientB) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([a.Id, b.Id], [PressureQuestion()]);
        var attemptA = await ExamApiFixture.StartAsync(clientA, testId);
        var attemptB = await ExamApiFixture.StartAsync(clientB, testId);

        var (textA, expectedA) = await ServedAsync(clientA, attemptA);
        var (textB, expectedB) = await ServedAsync(clientB, attemptB);
        textA.ShouldNotBe(textB);
        expectedA.ShouldNotBe(expectedB);

        // A answers right (comma as the separator), B copies A's answer.
        await AnswerAsync(clientA, attemptA, Format(expectedA).Replace('.', ','));
        await AnswerAsync(clientB, attemptB, Format(expectedA));

        (await SubmitAsync(clientA, attemptA)).ShouldBe(2m);
        (await SubmitAsync(clientB, attemptB)).ShouldBe(0m);
        var graded = (await fixture.AttemptAsync(attemptA)).Questions.Single();
        graded.IsCorrect.ShouldBe(true);
        graded.ExpectedValue.ShouldBe(expectedA);
    }

    [Fact]
    public async Task StudentPayloads_NeverContainTheFormulaRangesOrExpectedValue()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], [PressureQuestion()]);
        string start;
        using (var started = await client.PostAsync($"/api/v1/me/tests/{testId}/attempts", new { }))
        {
            start = await started.Content.ReadAsStringAsync(Ct);
        }

        var attemptId = JsonDocument.Parse(start).RootElement.GetProperty("attemptId").GetGuid();
        var payloads = new List<string> { start };
        using (var question = await client.GetAsync($"/api/v1/me/attempts/{attemptId}/questions/1"))
        {
            payloads.Add(await question.Content.ReadAsStringAsync(Ct));
        }

        using (var saved = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
                   new { answer = new { type = "calculated", value = "12,5" } }))
        {
            payloads.Add(await saved.Content.ReadAsStringAsync(Ct));
        }

        using (var again = await client.GetAsync($"/api/v1/me/attempts/{attemptId}/questions/1"))
        {
            payloads.Add(await again.Content.ReadAsStringAsync(Ct));
        }

        using (var state = await client.GetAsync($"/api/v1/me/attempts/{attemptId}/state"))
        {
            payloads.Add(await state.Content.ReadAsStringAsync(Ct));
        }

        var expected = (await fixture.AttemptAsync(attemptId)).Questions.Single().ExpectedValue!.Value;
        foreach (var payload in payloads)
        {
            foreach (var secret in new[] { "formula", "0.0981", "expected", "variables", "\"min\"", "\"max\"", "\"step\"", "\"tolerance\"", "{rho}" })
            {
                payload.ShouldNotContain(secret, Case.Insensitive, payload);
            }

            payload.ShouldNotContain(expected.ToString("R", CultureInfo.InvariantCulture));
        }

        var served = JsonDocument.Parse(payloads[1]).RootElement;
        served.GetProperty("type").GetString().ShouldBe("Calculated");
        served.GetProperty("unit").GetString().ShouldBe("bar");
        JsonDocument.Parse(payloads[3]).RootElement.GetProperty("savedAnswer").GetProperty("value").GetString().ShouldBe("12,5");
    }

    [Fact]
    public async Task InvalidNumber_IsRejected()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], [PressureQuestion()]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        await ExamApiFixture.QuestionAsync(client, attemptId, 1);

        using var saved = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
            new { answer = new { type = "calculated", value = "1,5.2" } });
        saved.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ApiClient.JsonAsync(saved)).GetProperty("code").GetString().ShouldBe("ANSWER_NUMBER_INVALID");
    }

    [Fact]
    public async Task SharedVariableGroup_ReusesValuesWithinTheAttempt()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var grouped = Pressure() with { SharedVariableGroup = "well-7" };
        var second = grouped with { Formula = "rho * 2" };
        var testId = await fixture.SeedTestAsync([student.Id],
        [
            PressureQuestion() with { AnswerKey = grouped },
            new QuestionContent(QuestionType.Calculated, "Twice {rho}?", 1, AnswerKey: second),
        ]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        var slots = (await fixture.AttemptAsync(attemptId)).Questions.OrderBy(q => q.Position).ToList();
        var first = CalculatedVariant.ParseValues(slots[0].VariablesJson);
        CalculatedVariant.ParseValues(slots[1].VariablesJson)["rho"].ShouldBe(first["rho"]);
        slots[1].ExpectedValue!.Value.ShouldBe((double)first["rho"] * 2, 1e-9);
    }

    [Fact]
    public async Task QuestionTimeLimit_LocksTheAnswer_AndAutoAdvances()
    {
        var (student, client) = await fixture.NewStudentAsync();
        static QuestionContent Timed(string text) => new(QuestionType.TrueFalse, text, 1, AnswerKey: new TrueFalseKey(true), TimeLimitSeconds: 10);
        var testId = await fixture.SeedTestAsync([student.Id], [Timed("Q1"), Timed("Q2"), ExamQuestions.SingleChoice("Q3")], Linear);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        var q1 = await ExamApiFixture.QuestionAsync(client, attemptId, 1);
        q1.GetProperty("questionDeadlineAt").GetDateTimeOffset().ShouldBe(fixture.Time.GetUtcNow().AddSeconds(10), TimeSpan.FromSeconds(1));
        fixture.Time.Advance(TimeSpan.FromSeconds(5));
        await ExpectAsync(SaveTrueFalse(client, attemptId, 1, true), HttpStatusCode.OK);

        // Past the deadline plus the 2 s grace the answer is locked.
        fixture.Time.Advance(TimeSpan.FromSeconds(8));
        (await ExpectAsync(SaveTrueFalse(client, attemptId, 1, false), HttpStatusCode.Conflict)).ShouldBe("QUESTION_TIME_EXPIRED");

        // Q2 is never answered: the next question opens only once its time is over, and the hub says so.
        await using var hub = fixture.Hub(client, attemptId, "tab");
        var expired = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        hub.On<JsonElement>("QuestionExpired", m => expired.TrySetResult(m.GetProperty("position").GetInt32()));
        await hub.StartAsync(Ct);
        await hub.InvokeAsync("Heartbeat", new { visible = true, focused = true, fullscreen = true, clientTime = fixture.Time.GetUtcNow() }, Ct);

        await ExamApiFixture.QuestionAsync(client, attemptId, 2);
        (await ExpectAsync(client.GetAsync($"/api/v1/me/attempts/{attemptId}/questions/3"), HttpStatusCode.Conflict))
            .ShouldBe("NAVIGATION_NOT_ALLOWED");
        fixture.Time.Advance(TimeSpan.FromSeconds(11));
        (await expired.Task.WaitAsync(TimeSpan.FromSeconds(10), Ct)).ShouldBe(2);
        (await ExamApiFixture.QuestionAsync(client, attemptId, 3)).TryGetProperty("questionDeadlineAt", out _).ShouldBeFalse();

        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Questions.Single(q => q.Position == 1).Answer.ShouldBe(new ApecShield.Domain.Questions.Answers.TrueFalseAnswer(true));
        attempt.Questions.Single(q => q.Position == 2).Answer.ShouldBeNull();
    }

    [Fact]
    public async Task TimeLimit_InAFreeNavigationTest_IsNotServed()
    {
        // Only possible for pool questions drawn from the bank; fixed questions are refused (see the content tests).
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], [ExamQuestions.SingleChoice("Q1")]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        (await ExamApiFixture.QuestionAsync(client, attemptId, 1)).TryGetProperty("questionDeadlineAt", out _).ShouldBeFalse();
    }

    private async Task<(string Text, double Expected)> ServedAsync(ApiClient client, Guid attemptId)
    {
        var text = (await ExamApiFixture.QuestionAsync(client, attemptId, 1)).GetProperty("text").GetString()!;
        text.ShouldNotContain("{rho}");
        var slot = (await fixture.AttemptAsync(attemptId)).Questions.Single();
        var values = CalculatedVariant.ParseValues(slot.VariablesJson);
        text.ShouldBe($"Density {values["rho"].ToString("F2", CultureInfo.InvariantCulture)} g/cm3, depth {values["h"].ToString("F0", CultureInfo.InvariantCulture)} m. Pressure?");
        slot.ExpectedValue!.Value.ShouldBe(0.0981 * (double)values["rho"] * (double)values["h"], 1e-9);
        return (text, slot.ExpectedValue.Value);
    }

    private static string Format(double value) => Math.Round(value, 2).ToString("F2", CultureInfo.InvariantCulture);

    private static async Task AnswerAsync(ApiClient client, Guid attemptId, string value)
    {
        using var saved = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
            new { answer = new { type = "calculated", value } });
        saved.StatusCode.ShouldBe(HttpStatusCode.OK, await saved.Content.ReadAsStringAsync(Ct));
    }

    private static async Task<decimal> SubmitAsync(ApiClient client, Guid attemptId)
    {
        using var submit = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit");
        submit.StatusCode.ShouldBe(HttpStatusCode.OK, await submit.Content.ReadAsStringAsync(Ct));
        return (await ApiClient.JsonAsync(submit)).GetProperty("score").GetDecimal();
    }

    private static Task<HttpResponseMessage> SaveTrueFalse(ApiClient client, Guid attemptId, int position, bool value) =>
        client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/{position}/answer", new { answer = new { type = "trueFalse", value } });

    private static async Task<string?> ExpectAsync(Task<HttpResponseMessage> call, HttpStatusCode status)
    {
        using var response = await call;
        var body = await response.Content.ReadAsStringAsync(Ct);
        response.StatusCode.ShouldBe(status, body);
        return status == HttpStatusCode.OK ? null : JsonDocument.Parse(body).RootElement.GetProperty("code").GetString();
    }
}
