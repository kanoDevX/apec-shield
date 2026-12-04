using System.Net;
using System.Text;
using System.Text.Json;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;
using ClosedXML.Excel;
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Results;

/// <summary>Acceptance criteria of backend prompt 06 (results, grading, restore, live controls, export).</summary>
public sealed class ResultsApiTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private const string Reason = "Network outage in computer lab 3";

    [Fact]
    public async Task RestoreResume_KeepsAnswers_AndGivesRemainingTimePlusExtraMinutes()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], configure: s => s with { DurationMinutes = 30, ShuffleOptions = false });
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        var option = await AnswerFirstOptionAsync(client, attemptId, 1);

        fixture.Time.Advance(TimeSpan.FromMinutes(10));
        using (var hidden = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/violations", new { type = "TabHidden" }))
        {
            hidden.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.TerminatedViolation);
        fixture.Time.Advance(TimeSpan.FromMinutes(5));

        using (var restore = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/attempts/{attemptId}/restore",
                   new { mode = "ResumeSameAttempt", extraMinutes = 5, reason = Reason }))
        {
            restore.StatusCode.ShouldBe(HttpStatusCode.OK, await restore.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            var body = await ApiClient.JsonAsync(restore);
            body.GetProperty("status").GetString().ShouldBe("ResumeAllowed");
            body.GetProperty("remainingSeconds").GetInt32().ShouldBe(25 * 60);
        }

        fixture.Time.Advance(TimeSpan.FromMinutes(2));
        await ExamApiFixture.RefreshedAsync(client);
        var resumedAt = fixture.Time.GetUtcNow();
        using (var resume = await client.PostAsync($"/api/v1/me/tests/{testId}/attempts", new { }))
        {
            resume.StatusCode.ShouldBe(HttpStatusCode.OK, await resume.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            var session = await ApiClient.JsonAsync(resume);
            session.GetProperty("attemptId").GetGuid().ShouldBe(attemptId);
            session.GetProperty("resumed").GetBoolean().ShouldBeTrue();
        }

        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Status.ShouldBe(AttemptStatus.InProgress);
        attempt.DeadlineAt.ShouldBe(resumedAt.AddMinutes(25), TimeSpan.FromSeconds(1));
        attempt.CheatingSuspected.ShouldBeTrue("the red badge survives a restore");
        var saved = (await ExamApiFixture.QuestionAsync(client, attemptId, 1)).GetProperty("savedAnswer");
        saved.GetProperty("optionId").GetString().ShouldBe(option);

        await using var db = fixture.Database.AsSystem();
        (await db.AccessRestorations.CountAsync(r => r.AttemptId == attemptId, TestContext.Current.CancellationToken)).ShouldBe(1);
        (await db.AuditLogs.CountAsync(l => l.Action == "ATTEMPT_RESTORED" && l.EntityId == attemptId.ToString(),
            TestContext.Current.CancellationToken)).ShouldBe(1);
    }

    [Fact]
    public async Task AnotherTeachersAttempt_Is404_ForEveryTeacherAction()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        var other = await fixture.OtherTeacherAsync();

        var requests = new List<Func<Task<HttpResponseMessage>>>
        {
            () => other.GetAsync($"/api/v1/attempts/{attemptId}"),
            () => other.PostAsync($"/api/v1/attempts/{attemptId}/restore", new { mode = "ResumeSameAttempt", extraMinutes = 0, reason = Reason }),
            () => other.PostAsync($"/api/v1/attempts/{attemptId}/force-end", new { reason = Reason }),
            () => other.PostAsync($"/api/v1/attempts/{attemptId}/add-time", new { minutes = 5, reason = Reason }),
            () => other.PostAsync($"/api/v1/attempts/{attemptId}/grade", new { items = new[] { new { questionId = Guid.NewGuid(), points = 1 } } }),
            () => other.GetAsync($"/api/v1/tests/{testId}/attempts"),
            () => other.GetAsync($"/api/v1/tests/{testId}/statistics"),
            () => other.GetAsync($"/api/v1/tests/{testId}/live"),
            () => other.GetAsync($"/api/v1/tests/{testId}/export"),
            () => other.PostAsync($"/api/v1/tests/{testId}/add-time-all", new { minutes = 5, reason = Reason }),
        };
        foreach (var request in requests)
        {
            using var response = await request();
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound, response.RequestMessage?.RequestUri?.ToString());
        }

        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Status.ShouldBe(AttemptStatus.InProgress);
        attempt.DeadlineAt.ShouldBe(attempt.StartedAt.AddMinutes(30));
    }

    [Fact]
    public async Task ForceEnd_And_AddTime_ChangeTheRunningAttempt()
    {
        var (first, firstClient) = await fixture.NewStudentAsync();
        var (second, secondClient) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([first.Id, second.Id]);
        var firstAttempt = await ExamApiFixture.StartAsync(firstClient, testId);
        var secondAttempt = await ExamApiFixture.StartAsync(secondClient, testId);
        var before = (await fixture.AttemptAsync(firstAttempt)).DeadlineAt;

        using (var add = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/tests/{testId}/add-time-all", new { minutes = 10, reason = Reason }))
        {
            add.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(add)).GetProperty("adjusted").GetInt32().ShouldBe(2);
        }

        (await fixture.AttemptAsync(firstAttempt)).DeadlineAt.ShouldBe(before.AddMinutes(10));

        using (var end = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/attempts/{secondAttempt}/force-end", new { reason = Reason }))
        {
            end.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var ended = await fixture.AttemptAsync(secondAttempt);
        ended.Status.ShouldBe(AttemptStatus.TerminatedByTeacher);
        ended.GradingStatus.ShouldNotBe(GradingStatus.NotGraded);

        using var again = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/attempts/{secondAttempt}/force-end", new { reason = Reason });
        again.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task GrantNewAttempt_AfterTimeout_LetsTheStudentStartAgain_EvenAfterTheWindow()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id],
            configure: s => s with { DurationMinutes = 1, AvailableUntil = fixture.Time.GetUtcNow().AddMinutes(5) });
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        fixture.Time.Advance(TimeSpan.FromMinutes(6));
        await fixture.Sweeper.EnforceDeadlinesAsync(CancellationToken.None);
        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.AutoSubmittedTimeout);

        using (var resume = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/attempts/{attemptId}/restore",
                   new { mode = "ResumeSameAttempt", extraMinutes = 5, reason = Reason }))
        {
            resume.StatusCode.ShouldBe(HttpStatusCode.Conflict, "a timed-out attempt can only get a new attempt");
        }

        using (var grant = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/attempts/{attemptId}/restore",
                   new { mode = "GrantNewAttempt", extraMinutes = 10, reason = Reason }))
        {
            grant.StatusCode.ShouldBe(HttpStatusCode.OK, await grant.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        }

        (await fixture.AttemptAsync(attemptId)).Status.ShouldBe(AttemptStatus.Voided);
        var startedAt = fixture.Time.GetUtcNow();
        var second = await ExamApiFixture.StartAsync(client, testId);
        second.ShouldNotBe(attemptId);
        var attempt = await fixture.AttemptAsync(second);
        attempt.AttemptNumber.ShouldBe(2);
        attempt.DeadlineAt.ShouldBe(startedAt.AddMinutes(1 + 10), TimeSpan.FromSeconds(1));
    }

    [Fact]
    public async Task Export_NeutralisesFormulaInjection_InXlsxAndCsv()
    {
        const string Evil = "=HYPERLINK(\"http://evil.example\",\"click\")";
        var (student, client) = await fixture.NewStudentAsync();
        await fixture.SetFullNameAsync(student.Id, Evil);
        var testId = await fixture.SeedTestAsync([student.Id], configure: s => s with { ShuffleOptions = false });
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        await AnswerFirstOptionAsync(client, attemptId, 1);
        using (var submit = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit"))
        {
            submit.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using (var xlsx = await (await fixture.TeacherAsync()).GetAsync($"/api/v1/tests/{testId}/export?format=xlsx&lang=ru"))
        {
            xlsx.StatusCode.ShouldBe(HttpStatusCode.OK);
            xlsx.Content.Headers.ContentDisposition!.FileNameStar.ShouldStartWith("APEC-Shield_Exam");
            await using var stream = new MemoryStream(await xlsx.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
            using var workbook = new XLWorkbook(stream);
            workbook.Worksheets.Select(w => w.Name).ShouldBe(["Результаты", "Вопросы", "Нарушения"]);
            var results = workbook.Worksheet(1);
            results.Cell(1, 1).GetString().ShouldBe("ФИО");
            // The leading apostrophe becomes Excel's quote prefix: shown and stored as text, never evaluated.
            var name = results.Cell(2, 1);
            name.HasFormula.ShouldBeFalse();
            name.DataType.ShouldBe(XLDataType.Text);
            name.Style.IncludeQuotePrefix.ShouldBeTrue();
            name.GetString().ShouldEndWith(Evil);
            results.Cell(2, 10).GetValue<decimal>().ShouldBe(50m);
        }

        using var csv = await (await fixture.TeacherAsync()).GetAsync($"/api/v1/tests/{testId}/export?format=csv");
        csv.StatusCode.ShouldBe(HttpStatusCode.OK);
        var text = Encoding.UTF8.GetString(await csv.Content.ReadAsByteArrayAsync(TestContext.Current.CancellationToken));
        text.ShouldContain("\"'=HYPERLINK(\"\"http://evil.example\"\",\"\"click\"\")\"");
        text.ShouldNotContain("\n=HYPERLINK");

        using var bad = await (await fixture.TeacherAsync()).GetAsync($"/api/v1/tests/{testId}/export?format=pdf");
        bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ScoreAndReview_RevealsAnswersOnlyAfterTheTestCloses()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var (classmate, classmateClient) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id, classmate.Id],
            configure: s => s with { ResultVisibility = ResultVisibility.ScoreAndReview, ShuffleOptions = false });
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        await AnswerFirstOptionAsync(client, attemptId, 1);
        using (var submit = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit"))
        {
            submit.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var classmateAttempt = await ExamApiFixture.StartAsync(classmateClient, testId);
        var open = await ResultAsync(client, attemptId);
        open.GetProperty("percent").GetDecimal().ShouldBe(50m);
        open.GetProperty("reviewAvailable").GetBoolean().ShouldBeFalse();
        open.TryGetProperty("review", out _).ShouldBeFalse();
        open.GetRawText().ShouldNotContain(ExamQuestions.Secret);

        using (var close = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/tests/{testId}/close"))
        {
            close.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await ResultAsync(client, attemptId)).GetProperty("reviewAvailable").GetBoolean()
            .ShouldBeFalse("a classmate is still writing");

        using (var submit = await classmateClient.PostAsync($"/api/v1/me/attempts/{classmateAttempt}/submit"))
        {
            submit.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var closed = await ResultAsync(client, attemptId);
        closed.GetProperty("reviewAvailable").GetBoolean().ShouldBeTrue();
        var first = closed.GetProperty("review")[0];
        first.GetProperty("isCorrect").GetBoolean().ShouldBeTrue();
        first.GetProperty("options").EnumerateArray().Count(o => o.GetProperty("isCorrect").GetBoolean()).ShouldBe(1);

        using var foreign = await classmateClient.GetAsync($"/api/v1/me/attempts/{attemptId}/result");
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task TerminatedAttempt_ShowsContactTeacherCode_WithoutScore()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        using (var hidden = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/violations", new { type = "TabHidden" }))
        {
            hidden.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var result = await ResultAsync(client, attemptId);
        result.GetProperty("messageCode").GetString().ShouldBe("RESULT_TERMINATED_CONTACT_TEACHER");
        result.TryGetProperty("score", out _).ShouldBeFalse();
    }

    [Fact]
    public async Task ManualGrade_CompletesEssayGrading_AndSurvivesRegrade()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var essay = new QuestionContent(QuestionType.Essay, "Explain Darcy's law", 5, AnswerKey: new EssayKey(300));
        var testId = await fixture.SeedTestAsync([student.Id], [ExamQuestions.SingleChoice("Q1"), essay],
            configure: s => s with { ShuffleOptions = false });
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        await AnswerFirstOptionAsync(client, attemptId, 1);
        await ExamApiFixture.QuestionAsync(client, attemptId, 2);
        using (var answer = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/2/answer",
                   new { answer = new { type = "essay", text = "Flow rate is proportional to the pressure gradient." } }))
        {
            answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using (var submit = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit"))
        {
            submit.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        (await fixture.AttemptAsync(attemptId)).GradingStatus.ShouldBe(GradingStatus.PendingManual);
        var detail = await DetailAsync(attemptId);
        var essayItem = detail.GetProperty("questions").EnumerateArray().Single(q => string.Equals(q.GetProperty("type").GetString(), "Essay", StringComparison.Ordinal));
        essayItem.GetProperty("needsManualGrading").GetBoolean().ShouldBeTrue();
        var essayId = essayItem.GetProperty("questionId").GetGuid();

        using (var tooMany = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/attempts/{attemptId}/grade",
                   new { items = new[] { new { questionId = essayId, points = 6m, comment = (string?)null } } }))
        {
            tooMany.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        using (var grade = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/attempts/{attemptId}/grade",
                   new { items = new[] { new { questionId = essayId, points = 4m, comment = "Good, add units." } } }))
        {
            grade.StatusCode.ShouldBe(HttpStatusCode.OK, await grade.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            var body = await ApiClient.JsonAsync(grade);
            body.GetProperty("gradingStatus").GetString().ShouldBe("Graded");
            body.GetProperty("score").GetDecimal().ShouldBe(5m);
        }

        using (var regrade = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/tests/{testId}/regrade"))
        {
            regrade.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(regrade)).GetProperty("scoreChanged").GetInt32().ShouldBe(0);
        }

        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Score.ShouldBe(5m);
        attempt.GradingStatus.ShouldBe(GradingStatus.Graded);
        await AssertResultsAndStatisticsAsync(testId);
    }

    private async Task AssertResultsAndStatisticsAsync(Guid testId)
    {
        using var list = await (await fixture.TeacherAsync()).GetAsync($"/api/v1/tests/{testId}/attempts?sort=score&descending=true");
        list.StatusCode.ShouldBe(HttpStatusCode.OK);
        var rows = (await ApiClient.JsonAsync(list)).GetProperty("rows").GetProperty("items");
        rows.GetArrayLength().ShouldBe(1);
        rows[0].GetProperty("percent").GetDecimal().ShouldBe(83.33m);
        rows[0].GetProperty("passed").GetBoolean().ShouldBeTrue();

        using var stats = await (await fixture.TeacherAsync()).GetAsync($"/api/v1/tests/{testId}/statistics");
        stats.StatusCode.ShouldBe(HttpStatusCode.OK);
        var statistics = await ApiClient.JsonAsync(stats);
        statistics.GetProperty("histogram").EnumerateArray().Sum(b => b.GetProperty("count").GetInt32()).ShouldBe(1);
        statistics.GetProperty("items").GetArrayLength().ShouldBe(2);
    }

    [Fact]
    public async Task MonitorHub_JoinsOnlyOwnTests_AndPushesNewAttempts()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id]);
        await using var monitor = fixture.MonitorHub(await fixture.TeacherAsync());
        await using var foreign = fixture.MonitorHub(await fixture.OtherTeacherAsync());
        var started = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        monitor.On<JsonElement>("AttemptChanged", row => started.TrySetResult(row));
        await monitor.StartAsync(TestContext.Current.CancellationToken);
        await foreign.StartAsync(TestContext.Current.CancellationToken);

        (await monitor.InvokeAsync<bool>("JoinTest", testId, TestContext.Current.CancellationToken)).ShouldBeTrue();
        (await foreign.InvokeAsync<bool>("JoinTest", testId, TestContext.Current.CancellationToken)).ShouldBeFalse();

        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        var row = await started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        row.GetProperty("attemptId").GetGuid().ShouldBe(attemptId);
        row.GetProperty("status").GetString().ShouldBe(nameof(AttemptStatus.InProgress));
        row.GetProperty("questionCount").GetInt32().ShouldBe(2);

        using var live = await (await fixture.TeacherAsync()).GetAsync($"/api/v1/tests/{testId}/live");
        live.StatusCode.ShouldBe(HttpStatusCode.OK);
        var snapshot = await ApiClient.JsonAsync(live);
        snapshot.GetProperty("attempts")[0].GetProperty("attemptId").GetGuid().ShouldBe(attemptId);
    }

    private static async Task<string> AnswerFirstOptionAsync(ApiClient client, Guid attemptId, int position)
    {
        var question = await ExamApiFixture.QuestionAsync(client, attemptId, position);
        var option = question.GetProperty("options")[0].GetProperty("id").GetString()!;
        using var answer = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/{position}/answer",
            new { answer = new { type = "singleChoice", optionId = option } });
        answer.StatusCode.ShouldBe(HttpStatusCode.OK);
        return option;
    }

    private static async Task<JsonElement> ResultAsync(ApiClient client, Guid attemptId)
    {
        using var response = await client.GetAsync($"/api/v1/me/attempts/{attemptId}/result");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return await ApiClient.JsonAsync(response);
    }

    private async Task<JsonElement> DetailAsync(Guid attemptId)
    {
        using var response = await (await fixture.TeacherAsync()).GetAsync($"/api/v1/attempts/{attemptId}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        return await ApiClient.JsonAsync(response);
    }
}
