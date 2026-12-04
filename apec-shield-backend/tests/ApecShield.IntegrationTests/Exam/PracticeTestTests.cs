using System.Net;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.IntegrationTests.Infrastructure;

namespace ApecShield.IntegrationTests.Exam;

/// <summary>BE12 F10: practice tests — no violations, unlimited attempts, instant feedback, outside the gradebook.</summary>
public sealed class PracticeTestTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private Task<Guid> PracticeAsync(Guid studentId) => fixture.SeedTestAsync([studentId], configure: s => s with
    {
        Kind = TestKind.Practice,
        AntiCheat = TestKindPreset.For(TestKind.Practice).AntiCheat,
        MaxAttempts = 1,
    });

    [Fact]
    public async Task Violations_AreNeverRecorded()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await PracticeAsync(student.Id);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);

        foreach (var type in new[] { "TabHidden", "FullscreenExit", "ClipboardAttempt" })
        {
            using var response = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/violations", new { type });
            response.StatusCode.ShouldBe(HttpStatusCode.OK, type + ": " + await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            (await ApiClient.JsonAsync(response)).GetProperty("action").GetString().ShouldBe("Logged");
        }

        (await fixture.ViolationsAsync(attemptId)).ShouldBeEmpty();
        var attempt = await fixture.AttemptAsync(attemptId);
        attempt.Status.ShouldBe(AttemptStatus.InProgress);
        attempt.IsPractice.ShouldBeTrue();
        attempt.ViolationCount.ShouldBe(0);
    }

    [Fact]
    public async Task Answers_GetInstantFeedback_AndAreFinal()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await PracticeAsync(student.Id);
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        var options = (await ExamApiFixture.QuestionAsync(client, attemptId, 1)).GetProperty("options").EnumerateArray().ToList();
        var right = options.Single(o => string.Equals(o.GetProperty("text").GetString(), "Right", StringComparison.Ordinal)).GetProperty("id").GetString();
        var wrong = options.Single(o => string.Equals(o.GetProperty("text").GetString(), "Wrong", StringComparison.Ordinal)).GetProperty("id").GetString();

        using (var answer = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
                   new { answer = new { type = "singleChoice", optionId = wrong } }))
        {
            answer.StatusCode.ShouldBe(HttpStatusCode.OK, await answer.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            var feedback = (await ApiClient.JsonAsync(answer)).GetProperty("feedback");
            feedback.GetProperty("isCorrect").GetBoolean().ShouldBeFalse();
            feedback.GetProperty("correctOptionIds").EnumerateArray().Select(e => e.GetString()).ShouldBe([right]);
            feedback.GetProperty("explanation").GetString().ShouldBe($"{ExamQuestions.Secret}-explanation");
        }

        using (var change = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
                   new { answer = new { type = "singleChoice", optionId = right } }))
        {
            change.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await ApiClient.JsonAsync(change)).GetProperty("code").GetString().ShouldBe("PRACTICE_ANSWER_FINAL");
        }

        using var same = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
            new { answer = new { type = "singleChoice", optionId = wrong } });
        same.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ApiClient.JsonAsync(same)).GetProperty("feedback").GetProperty("isCorrect").GetBoolean().ShouldBeFalse();
    }

    [Fact]
    public async Task Attempts_AreUnlimited_AndExcludedFromStatisticsAndTheGradebook()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await PracticeAsync(student.Id);
        for (var i = 0; i < 3; i++)
        {
            var attemptId = await ExamApiFixture.StartAsync(client, testId);
            using var submit = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit");
            submit.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        var teacher = await fixture.TeacherAsync();
        using (var stats = await teacher.GetAsync($"/api/v1/tests/{testId}/statistics"))
        {
            stats.StatusCode.ShouldBe(HttpStatusCode.OK, await stats.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
            (await ApiClient.JsonAsync(stats)).GetProperty("started").GetInt32().ShouldBe(0);
        }

        using (var withPractice = await teacher.GetAsync($"/api/v1/tests/{testId}/statistics?includePractice=true"))
        {
            (await ApiClient.JsonAsync(withPractice)).GetProperty("started").GetInt32().ShouldBe(1);
        }

        using (var test = await teacher.GetAsync($"/api/v1/tests/{testId}"))
        {
            var moduleId = (await ApiClient.JsonAsync(test)).GetProperty("moduleId").GetGuid();
            using var gradebook = await teacher.GetAsync($"/api/v1/modules/{moduleId}/statistics");
            (await ApiClient.JsonAsync(gradebook)).GetProperty("tests").GetArrayLength().ShouldBe(0);
        }

        using var eligibility = await client.GetAsync($"/api/v1/me/tests/{testId}/eligibility");
        var body = await ApiClient.JsonAsync(eligibility);
        body.GetProperty("eligible").GetBoolean().ShouldBeTrue();
        body.TryGetProperty("attemptsLeft", out _).ShouldBeFalse("unlimited: null is omitted from the response");
        body.GetProperty("kind").GetString().ShouldBe("Practice");
    }
}
