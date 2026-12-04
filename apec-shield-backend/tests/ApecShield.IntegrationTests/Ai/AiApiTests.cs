using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Integrity;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Ai;

/// <summary>Acceptance criteria of backend prompt 07 (AI gateway, file hand-off, HMAC signatures, callbacks).</summary>
public sealed partial class AiApiTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private static readonly string[] UnknownRefs = ["q_unknown"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Import_ValidDocx_IsQueued_SentSigned_AndCompletedWithADraftByTheCallback()
    {
        fixture.AiService.Reset();
        var testId = await fixture.SeedDraftTestAsync();
        var document = TestDocuments.Docx();

        using var accepted = await (await fixture.TeacherAsync()).PostContentAsync("/api/v1/ai/import",
            Form(document, "Вопросы.docx", testId));
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted, await accepted.Content.ReadAsStringAsync(Ct));
        var jobId = (await ApiClient.JsonAsync(accepted)).GetProperty("jobId").GetGuid();
        fixture.AiService.Requests.ShouldBeEmpty("the AI service is never called inside the HTTP request");

        (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeTrue();
        var sent = fixture.AiService.Requests.Single();
        sent.Path.ShouldBe("/v1/jobs/question-import");
        sent.SignatureValid.ShouldBeTrue();
        sent.ContentType!.ShouldStartWith("multipart/form-data");
        sent.BodyText.ShouldContain($"\"jobId\":\"{jobId}\"");
        sent.BodyText.ShouldContain("\"targetTestLanguage\":\"ru\"");
        sent.Body.AsSpan().IndexOf(document).ShouldBeGreaterThan(0, "the uploaded file is forwarded unchanged");
        (await JobAsync(jobId)).GetProperty("status").GetString().ShouldBe("Processing");

        using (var callback = await fixture.SendCallbackAsync(fixture.SignCallback(new
               {
                   jobId,
                   type = "QuestionImport",
                   status = "Completed",
                   modelUsed = "qwen/qwen3-235b-a22b:free",
                   durationMs = 1234,
                   result = new
                   {
                       detectedLanguage = "ru",
                       questions = new[]
                       {
                           new
                           {
                               clientRef = "q1", type = "SingleChoice", text = "Что такое пористость?", points = 1,
                               difficulty = "Medium", answerSource = "Marked", confidence = 0.93,
                               options = new[] { new { text = "Доля пор", isCorrect = true }, new { text = "Масса", isCorrect = false } },
                           },
                       },
                       stats = new { pages = 1, characters = 40, questionsFound = 1, chunks = 1 },
                   },
               })))
        {
            callback.StatusCode.ShouldBe(HttpStatusCode.OK, await callback.Content.ReadAsStringAsync(Ct));
        }

        var job = await JobAsync(jobId);
        job.GetProperty("status").GetString().ShouldBe("Completed");
        job.GetProperty("modelUsed").GetString().ShouldBe("qwen/qwen3-235b-a22b:free");
        job.GetProperty("result").GetProperty("questions")[0].GetProperty("text").GetString().ShouldBe("Что такое пористость?");
        await using (var db = fixture.Database.AsSystem())
        {
            (await db.Questions.CountAsync(q => q.TestId == testId, Ct)).ShouldBe(0, "a draft is never inserted automatically");
        }

        using var foreign = await (await fixture.OtherTeacherAsync()).GetAsync($"/api/v1/ai/jobs/{jobId}");
        foreign.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Import_RejectsZipBombs_Macros_PublishedTests_AndForeignTests()
    {
        var draft = await fixture.SeedDraftTestAsync();
        var teacher = await fixture.TeacherAsync();

        await ShouldFailAsync(teacher, Form(TestDocuments.ZipBombDocx(), "bomb.docx", draft), HttpStatusCode.BadRequest, "FILE_ARCHIVE_UNSAFE");
        await ShouldFailAsync(teacher, Form(TestDocuments.XlsxWithMacros(), "macro.xlsx", draft), HttpStatusCode.BadRequest,
            "FILE_MACROS_NOT_ALLOWED");
        await ShouldFailAsync(teacher, Form("MZ\u0090\0"u8.ToArray(), "tool.exe", draft), HttpStatusCode.BadRequest, "FILE_TYPE_NOT_ALLOWED");

        var published = await fixture.SeedTestAsync([]);
        await ShouldFailAsync(teacher, Form(TestDocuments.Docx(), "q.docx", published), HttpStatusCode.Conflict,
            "AI_IMPORT_TEST_NOT_EDITABLE");
        await ShouldFailAsync(await fixture.OtherTeacherAsync(), Form(TestDocuments.Docx(), "q.docx", draft), HttpStatusCode.NotFound,
            "TEST_NOT_FOUND");

        await using var db = fixture.Database.AsSystem();
        (await db.AiJobs.CountAsync(j => j.TestId == draft || j.TestId == published, Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task Callback_NeedsAValidFreshUnreplayedSignature_AndIsIdempotent()
    {
        fixture.AiService.Reset();
        var (testId, attemptId) = await FinishedAttemptAsync();
        var jobId = await RequestAnalysisAsync(attemptId);
        (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeTrue();
        var request = JsonDocument.Parse(fixture.AiService.Requests.Single().Body).RootElement;
        var questionRef = request.GetProperty("questions")[0].GetProperty("questionRef").GetString()!;
        var body = HighRiskResult(jobId, questionRef);
        var valid = fixture.SignCallback(body);
        await ShouldBeUnauthorizedAsync(valid.WithSignature(valid.Signature[..^2] + "00"));
        await ShouldBeUnauthorizedAsync(fixture.SignCallback(body, timestamp: fixture.Time.GetUtcNow().AddSeconds(-301).ToUnixTimeSeconds()));
        await ShouldBeUnauthorizedAsync(fixture.SignCallback(body, keyId: "ai-2"));
        // Rotation window: the previous key id is accepted only with the previous secret, never with the current one.
        await ShouldBeUnauthorizedAsync(fixture.SignCallback(body, keyId: "ai-0"));
        await ShouldBeUnauthorizedAsync(fixture.SignCallback(body, keyId: "ai-1", secret: fixture.Factory.AiPreviousCallbackSecret));

        using (var accepted = await fixture.SendCallbackAsync(valid))
        {
            accepted.StatusCode.ShouldBe(HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync(Ct));
            (await ApiClient.JsonAsync(accepted)).GetProperty("changed").GetBoolean().ShouldBeTrue();
        }

        await ShouldBeUnauthorizedAsync(valid); // replayed nonce
        using (var previousKey = await fixture.SendCallbackAsync(
                   fixture.SignCallback(body, keyId: "ai-0", secret: fixture.Factory.AiPreviousCallbackSecret)))
        {
            previousKey.StatusCode.ShouldBe(HttpStatusCode.OK, "the previous key is valid during the rotation window");
        }

        using (var again = await fixture.SendCallbackAsync(fixture.SignCallback(body)))
        {
            again.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(again)).GetProperty("changed").GetBoolean().ShouldBeFalse();
        }

        await using (var db = fixture.Database.AsSystem())
        {
            var report = await db.IntegrityReports.SingleAsync(r => r.SourceJobId == jobId, Ct);
            report.AttemptId.ShouldBe(attemptId);
            report.RiskLevel.ShouldBe(RiskLevel.High);
            report.SummaryText.ShouldBe("Очень быстрые ответы.");
            report.SignalsJson.ShouldNotContain(questionRef);
        }

        var job = await JobAsync(jobId);
        job.GetProperty("status").GetString().ShouldBe("Completed");
        job.GetProperty("reportIds").GetArrayLength().ShouldBe(1);
        using (var list = await (await fixture.TeacherAsync()).GetAsync($"/api/v1/integrity-reports?testId={testId}"))
        {
            list.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(list))[0].GetProperty("attemptId").GetGuid().ShouldBe(attemptId);
        }

        await ShouldBeHiddenFromOtherTeacherAsync($"/api/v1/integrity-reports/{job.GetProperty("reportIds")[0].GetGuid()}",
            $"/api/v1/integrity-reports?testId={testId}", $"/api/v1/ai/jobs/{jobId}");
    }

    private static object HighRiskResult(Guid jobId, string questionRef) => new
    {
        jobId,
        type = "AttemptAnalysis",
        status = "Completed",
        modelUsed = "meta-llama/llama-3.3-70b-instruct:free",
        result = new
        {
            riskScore = 72,
            riskLevel = "High",
            signals = new[]
            {
                new { code = "FAST_CORRECT_HARD", severity = "High", weight = 25, questionRefs = new[] { questionRef },
                    evidence = new { timeMs = 4200, cohortMedianMs = 38000 } },
            },
            summary = "<img src=x onerror=alert(1)>Очень быстрые ответы.",
            summarySource = "llm",
        },
    };

    private async Task ShouldBeHiddenFromOtherTeacherAsync(params string[] urls)
    {
        var other = await fixture.OtherTeacherAsync();
        foreach (var url in urls)
        {
            using var hidden = await other.GetAsync(url);
            hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound, url);
        }
    }

    [Fact]
    public async Task InvalidResult_FailsTheJob_WithoutCreatingAReport()
    {
        fixture.AiService.Reset();
        var (_, attemptId) = await FinishedAttemptAsync();
        var jobId = await RequestAnalysisAsync(attemptId);
        (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeTrue();

        using var response = await fixture.SendCallbackAsync(fixture.SignCallback(new
        {
            jobId,
            type = "AttemptAnalysis",
            status = "Completed",
            result = new { riskScore = 72, riskLevel = "High", summary = "x",
                signals = new[] { new { code = "FAST", severity = "High", weight = 5, questionRefs = UnknownRefs } } },
        }));

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ApiClient.JsonAsync(response)).GetProperty("code").GetString().ShouldBe("AI_RESULT_INVALID");
        var job = await JobAsync(jobId);
        job.GetProperty("errorCode").GetString().ShouldBe("AI_RESULT_INVALID");
        job.GetProperty("reportIds").GetArrayLength().ShouldBe(0);
    }

    [Fact]
    public async Task AutomaticAnalyses_WaitForTheCohortBaseline_AndSendNoPersonalData()
    {
        fixture.AiService.Reset();
        var students = new List<(Guid Id, string UserName, ApiClient Client)>();
        for (var i = 0; i < 5; i++)
        {
            var (user, client) = await fixture.NewStudentAsync();
            await fixture.SetFullNameAsync(user.Id, $"Айгерім Студент{i}");
            students.Add((user.Id, user.UserName!, client));
        }

        var testId = await fixture.SeedTestAsync(students.Select(s => s.Id), configure: s => s with { ShuffleOptions = false });
        for (var i = 0; i < 4; i++)
        {
            await FinishAsync(students[i].Client, testId);
        }

        await fixture.AiJobs.PlanAsync(Ct);
        (await JobsOfAsync(testId, AiJobType.AttemptAnalysis)).ShouldBeEmpty("four attempts are below the cohort baseline");

        await FinishAsync(students[4].Client, testId);
        await fixture.AiJobs.PlanAsync(Ct);
        await fixture.AiJobs.PlanAsync(Ct);
        var jobs = await JobsOfAsync(testId, AiJobType.AttemptAnalysis);
        jobs.Count.ShouldBe(5, "one job per attempt, planned once");
        jobs.ShouldAllBe(j => j.IsAutomatic && j.RequestedById == fixture.Teacher.Id && j.Status == AiJobStatus.Queued);

        (await fixture.AiJobs.DispatchAsync(jobs[0].Id, Ct)).ShouldBeTrue();
        var sent = fixture.AiService.Requests.Single();
        sent.Path.ShouldBe("/v1/jobs/attempt-analysis");
        AssertNoPersonalData(sent.BodyText, jobs[0].Id, students.Select(s => s.UserName), testId);
        var analysis = JsonDocument.Parse(sent.Body).RootElement;
        analysis.GetProperty("cohort").GetProperty("attemptsCount").GetInt32().ShouldBe(5);
        analysis.GetProperty("attemptRef").GetString()!.ShouldMatch("^a_[0-9a-f]{16}$");

        using (var close = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/tests/{testId}/close"))
        {
            close.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await CohortAnalysisCreatesACohortReportAsync(testId, students.Select(s => s.UserName).ToList());
    }

    private async Task CohortAnalysisCreatesACohortReportAsync(Guid testId, IReadOnlyList<string> userNames)
    {
        await fixture.AiJobs.PlanAsync(Ct);
        var cohort = (await JobsOfAsync(testId, AiJobType.CohortAnalysis)).ShouldHaveSingleItem();
        (await fixture.AiJobs.DispatchAsync(cohort.Id, Ct)).ShouldBeTrue();
        var cohortRequest = fixture.AiService.Requests[^1];
        cohortRequest.Path.ShouldBe("/v1/jobs/cohort-analysis");
        AssertNoPersonalData(cohortRequest.BodyText, cohort.Id, userNames, testId);

        var attemptRefs = JsonDocument.Parse(cohortRequest.Body).RootElement.GetProperty("attempts").EnumerateArray()
            .Select(a => a.GetProperty("attemptRef").GetString()!).ToList();
        using (var callback = await fixture.SendCallbackAsync(fixture.SignCallback(new
               {
                   jobId = cohort.Id,
                   type = "CohortAnalysis",
                   status = "Completed",
                   result = new
                   {
                       pairs = new[]
                       {
                           new { attemptRefA = attemptRefs[0], attemptRefB = attemptRefs[1], level = "Medium", sharedWrongAnswers = 2,
                               sharedWrongRate = 1.0, answerSyncScore = 0.4 },
                       },
                       summary = "Two attempts share the same answers.",
                   },
               })))
        {
            callback.StatusCode.ShouldBe(HttpStatusCode.OK, await callback.Content.ReadAsStringAsync(Ct));
        }

        await using var db = fixture.Database.AsSystem();
        var report = await db.IntegrityReports.SingleAsync(r => r.SourceJobId == cohort.Id, Ct);
        report.Kind.ShouldBe(IntegrityReportKind.Cohort);
        report.AttemptId.ShouldBeNull();
        report.RiskLevel.ShouldBe(RiskLevel.Medium);
    }

    [Fact]
    public async Task UnreachableAiService_KeepsTheJobQueuedWithBackoff_ThenFailsAsUnavailable()
    {
        fixture.AiService.Reset();
        var (_, attemptId) = await FinishedAttemptAsync();
        var jobId = await RequestAnalysisAsync(attemptId);
        fixture.AiService.ResponseStatus = HttpStatusCode.ServiceUnavailable;
        try
        {
            for (var attempt = 1; attempt <= AiJob.MaxDispatchAttempts; attempt++)
            {
                (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeFalse();
                var job = await StoredJobAsync(jobId);
                job.DispatchAttempts.ShouldBe(attempt);
                if (attempt < AiJob.MaxDispatchAttempts)
                {
                    job.Status.ShouldBe(AiJobStatus.Queued);
                    job.NextDispatchAt.ShouldNotBeNull();
                    (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeFalse("not due before the back-off ends");
                    fixture.Time.SetUtcNow(job.NextDispatchAt.Value);
                }
                else
                {
                    job.Status.ShouldBe(AiJobStatus.Failed);
                    job.ErrorCode.ShouldBe(AiJob.ServiceUnavailableCode);
                }
            }

            fixture.AiService.Requests.Count.ShouldBeGreaterThanOrEqualTo(AiJob.MaxDispatchAttempts);
            fixture.AiService.Requests.ShouldAllBe(r => r.SignatureValid, "every retry is signed afresh");
            fixture.AiService.Requests.Select(r => r.Body.Length).Distinct().Count().ShouldBe(1);
        }
        finally
        {
            fixture.AiService.Reset();
        }
    }

    private static void AssertNoPersonalData(string json, Guid jobId, IEnumerable<string> userNames, Guid testId)
    {
        GuidPattern().Matches(json).Select(m => m.Value).ShouldAllBe(g => g == jobId.ToString("D"),
            "no database id except the shared job id");
        json.ShouldNotContain(testId.ToString("N"), Case.Insensitive);
        json.ShouldNotContain("Айгерім", Case.Insensitive);
        json.ShouldNotContain("Студент", Case.Insensitive);
        foreach (var userName in userNames)
        {
            json.ShouldNotContain(userName, Case.Insensitive);
        }

        json.ShouldNotContain("Exam ", Case.Sensitive, "no test title");
        json.ShouldNotContain("Right", Case.Sensitive, "no option text");
    }

    private async Task<(Guid TestId, Guid AttemptId)> FinishedAttemptAsync()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], configure: s => s with { ShuffleOptions = false });
        return (testId, await FinishAsync(client, testId));
    }

    private static async Task<Guid> FinishAsync(ApiClient student, Guid testId)
    {
        var attemptId = await ExamApiFixture.StartAsync(student, testId);
        using var submit = await student.PostAsync($"/api/v1/me/attempts/{attemptId}/submit");
        submit.StatusCode.ShouldBe(HttpStatusCode.OK, await submit.Content.ReadAsStringAsync(Ct));
        return attemptId;
    }

    private async Task<Guid> RequestAnalysisAsync(Guid attemptId)
    {
        using var response = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/ai/analysis/attempts/{attemptId}");
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync(Ct));
        var jobId = (await ApiClient.JsonAsync(response)).GetProperty("jobId").GetGuid();
        using var repeated = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/ai/analysis/attempts/{attemptId}");
        (await ApiClient.JsonAsync(repeated)).GetProperty("jobId").GetGuid().ShouldBe(jobId, "one pending job per attempt");
        return jobId;
    }

    private async Task<JsonElement> JobAsync(Guid jobId)
    {
        using var response = await (await fixture.TeacherAsync()).GetAsync($"/api/v1/ai/jobs/{jobId}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await ApiClient.JsonAsync(response);
    }

    private async Task<AiJob> StoredJobAsync(Guid jobId)
    {
        await using var db = fixture.Database.AsSystem();
        return await db.AiJobs.AsNoTracking().SingleAsync(j => j.Id == jobId, Ct);
    }

    private async Task<List<AiJob>> JobsOfAsync(Guid testId, AiJobType type)
    {
        await using var db = fixture.Database.AsSystem();
        return await db.AiJobs.AsNoTracking().Where(j => j.TestId == testId && j.Type == type).OrderBy(j => j.CreatedAt)
            .ToListAsync(Ct);
    }

    private async Task ShouldBeUnauthorizedAsync(SignedCallback callback)
    {
        using var response = await fixture.SendCallbackAsync(callback);
        response.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
        (await ApiClient.JsonAsync(response)).GetProperty("code").GetString().ShouldBe("AI_SIGNATURE_INVALID");
    }

    private static async Task ShouldFailAsync(ApiClient teacher, MultipartFormDataContent form, HttpStatusCode status, string code)
    {
        using (form)
        {
            using var response = await teacher.PostContentAsync("/api/v1/ai/import", form);
            response.StatusCode.ShouldBe(status, await response.Content.ReadAsStringAsync(Ct));
            (await ApiClient.JsonAsync(response)).GetProperty("code").GetString().ShouldBe(code);
        }
    }

    private static MultipartFormDataContent Form(byte[] file, string fileName, Guid testId)
    {
        var form = new MultipartFormDataContent();
        var part = new ByteArrayContent(file);
        part.Headers.ContentType = new("application/octet-stream");
        form.Add(part, "file", fileName);
        form.Add(new StringContent(testId.ToString()), "testId");
        form.Add(new StringContent("false"), "suggestAnswers");
        form.Add(new StringContent("1"), "defaultPoints");
        return form;
    }

    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.None, 1000)]
    private static partial Regex GuidPattern();
}
