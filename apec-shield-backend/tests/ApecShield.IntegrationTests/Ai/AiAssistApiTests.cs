using System.Net;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.RegularExpressions;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Ai;

/// <summary>
/// Acceptance tests: AI gateway extensions: feature flags, quota units, generation and
/// translation flowing through the normal question validation, quality reports, essay assist without personal data,
/// calculated variants. Own fixture: feature flags and the quota setting are global.
/// </summary>
public sealed partial class AiAssistApiTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private const string RemainingHeader = "X-AI-Quota-Remaining";

    private static readonly string[] LowAgreement = ["LOW_AGREEMENT"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EachEndpoint_Answers403_WhenItsFeatureIsOff()
    {
        var teacher = await fixture.TeacherAsync();
        var testId = await fixture.SeedTestAsync([]);
        var questionId = await QuestionIdAsync(testId);
        await ShouldBeDisabledAsync(teacher.PostAsync("/api/v1/ai/essay-assist", new { testId, questionId }), "AiEssayAssist is off by default");

        var admin = await fixture.AdminAsync();
        string[] features = [FeatureNames.AiQuestionGeneration, FeatureNames.AiTranslation, FeatureNames.AiQualityReview];
        try
        {
            foreach (var feature in features)
            {
                await SetFeatureAsync(admin, feature, false);
            }

            using (var form = GenerationForm(TestDocuments.Docx(), await fixture.SeedDraftTestAsync(), 5))
            {
                await ShouldBeDisabledAsync(teacher.PostContentAsync("/api/v1/ai/generate-questions", form), "generation");
            }

            await ShouldBeDisabledAsync(teacher.PostAsync("/api/v1/ai/translate", new { testId, targetLanguage = "ru" }), "translation");
            await ShouldBeDisabledAsync(teacher.PostAsync("/api/v1/ai/quality-review", new { testId }), "quality review");
            await ShouldBeDisabledAsync(teacher.PostAsync("/api/v1/ai/calculated-variants", new { questionId }), "calculated variants");
            await ShouldBeDisabledAsync(teacher.PostAsync($"/api/v1/ai/jobs/{Guid.NewGuid()}/translated-test",
                new { questions = Array.Empty<object>() }), "applying a translation");
        }
        finally
        {
            foreach (var feature in features)
            {
                await SetFeatureAsync(admin, feature, true);
            }
        }

        await using var db = fixture.Database.AsSystem();
        (await db.AiJobs.CountAsync(j => j.TestId == testId, Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task Generation_WithoutTopicHint_IsDispatched()
    {
        fixture.AiService.Reset();
        using var form = GenerationForm(TestDocuments.Docx(), await fixture.SeedDraftTestAsync(), 5);
        using var accepted = await (await fixture.TeacherAsync()).PostContentAsync("/api/v1/ai/generate-questions", form);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted, await accepted.Content.ReadAsStringAsync(Ct));
        var jobId = (await ApiClient.JsonAsync(accepted)).GetProperty("jobId").GetGuid();

        (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeTrue();
        fixture.AiService.Requests.Single().BodyText.ShouldNotContain("topicHint\":\"");
    }

    [Fact]
    public async Task JobThatCannotBePrepared_FailsAfterTheLastAttempt_InsteadOfStayingQueued()
    {
        fixture.AiService.Reset();
        using var form = GenerationForm(TestDocuments.Docx(), await fixture.SeedDraftTestAsync(), 5);
        using var accepted = await (await fixture.TeacherAsync()).PostContentAsync("/api/v1/ai/generate-questions", form);
        var jobId = (await ApiClient.JsonAsync(accepted)).GetProperty("jobId").GetGuid();
        await using (var db = fixture.Database.AsSystem())
        {
            await db.AiJobs.Where(j => j.Id == jobId).ExecuteUpdateAsync(s => s.SetProperty(j => j.ParametersJson, "{\"count\":"), Ct);
        }

        for (var attempt = 1; attempt <= AiJob.MaxDispatchAttempts; attempt++)
        {
            (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeFalse();
            await using var db = fixture.Database.AsSystem();
            var job = await db.AiJobs.AsNoTracking().SingleAsync(j => j.Id == jobId, Ct);
            job.DispatchAttempts.ShouldBe(attempt);
            if (attempt < AiJob.MaxDispatchAttempts)
            {
                job.Status.ShouldBe(AiJobStatus.Queued);
                fixture.Time.SetUtcNow(job.NextDispatchAt!.Value);
            }
            else
            {
                job.Status.ShouldBe(AiJobStatus.Failed);
                job.ErrorCode.ShouldBe(AiJob.PreparationFailedCode);
            }
        }

        fixture.AiService.Requests.ShouldBeEmpty("nothing is sent for a job that cannot be prepared");
    }

    [Fact]
    public async Task Generation_CountsUnits_IsSentAsMultipart_AndTheDraftGoesThroughBulkInsert()
    {
        fixture.AiService.Reset();
        var testId = await fixture.SeedDraftTestAsync();
        var teacher = await fixture.TeacherAsync();
        using var form = GenerationForm(TestDocuments.Docx(), testId, 12, topicHint: "Пористость пород");
        using var accepted = await teacher.PostContentAsync("/api/v1/ai/generate-questions", form);
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted, await accepted.Content.ReadAsStringAsync(Ct));
        accepted.Headers.GetValues(RemainingHeader).Single().ShouldNotBeNullOrEmpty();
        var body = await ApiClient.JsonAsync(accepted);
        body.GetProperty("quotaUnits").GetInt32().ShouldBe(2, "12 questions = 2 units");
        var jobId = body.GetProperty("jobId").GetGuid();

        (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeTrue();
        var sent = fixture.AiService.Requests.Single();
        sent.Path.ShouldBe("/v1/jobs/question-generation");
        sent.SignatureValid.ShouldBeTrue();
        sent.ContentType!.ShouldStartWith("multipart/form-data");
        sent.BodyText.ShouldContain("\"count\":12");
        sent.BodyText.ShouldContain("\"difficultyMix\":{\"easy\":20,\"medium\":50,\"hard\":30}");

        await CallbackAsync(GenerationResult(jobId));

        var job = await JobAsync(teacher, jobId);
        job.GetProperty("status").GetString().ShouldBe("Completed");
        var draft = job.GetProperty("result").GetProperty("questions")[0];
        draft.GetProperty("sourceQuote").GetString().ShouldBe("Пористость — доля объёма пор в породе.");

        using (var bulk = await teacher.PostAsync($"/api/v1/tests/{testId}/questions/bulk", new
               {
                   source = "AiGenerated",
                   questions = new[]
                   {
                       new
                       {
                           type = "SingleChoice", text = draft.GetProperty("text").GetString(), points = 1, aiConfidence = 0.8,
                           options = new[] { new { text = "Доля пор", isCorrect = true }, new { text = "Масса", isCorrect = false } },
                       },
                   },
               }))
        {
            bulk.StatusCode.ShouldBe(HttpStatusCode.OK, await bulk.Content.ReadAsStringAsync(Ct));
        }

        await using var db = fixture.Database.AsSystem();
        var inserted = await db.Questions.SingleAsync(q => q.TestId == testId, Ct);
        inserted.Source.ShouldBe(QuestionSource.AiGenerated);
        inserted.AiConfidence.ShouldBe(0.8m);
        var audit = await db.AuditLogs.SingleAsync(l => l.Action == "AI_REQUESTED" && l.EntityId == jobId.ToString(), Ct);
        audit.DetailsJson.ShouldNotBeNull().ShouldContain("QuestionGeneration");
        audit.DetailsJson.ShouldNotContain("Пористость", Case.Insensitive, "the request is audited, not its content");
    }

    private static object GenerationResult(Guid jobId) => new
    {
        jobId,
        type = "QuestionGeneration",
        status = "Completed",
        modelUsed = "qwen/qwen3-235b-a22b:free",
        result = new
        {
            questions = new[]
            {
                new
                {
                    clientRef = "g1", type = "SingleChoice", text = "Что такое пористость?", points = 1, difficulty = "Easy",
                    answerSource = "AiSuggested", confidence = 0.8, bloomLevel = "Remember",
                    sourceQuote = "Пористость — доля объёма пор в породе.",
                    options = new[] { new { text = "Доля пор", isCorrect = true }, new { text = "Масса", isCorrect = false } },
                },
            },
        },
    };

    [Fact]
    public async Task Generation_RejectsBadParameters_AndForeignTargets()
    {
        var teacher = await fixture.TeacherAsync();
        var draft = await fixture.SeedDraftTestAsync();
        using (var tooMany = GenerationForm(TestDocuments.Docx(), draft, 51))
        {
            await ShouldFailAsync(teacher.PostContentAsync("/api/v1/ai/generate-questions", tooMany), HttpStatusCode.BadRequest, "VALIDATION_FAILED");
        }

        using (var foreign = GenerationForm(TestDocuments.Docx(), draft, 5))
        {
            await ShouldFailAsync((await fixture.OtherTeacherAsync()).PostContentAsync("/api/v1/ai/generate-questions", foreign),
                HttpStatusCode.NotFound, "TEST_NOT_FOUND");
        }

        using var unknownCategory = GenerationForm(TestDocuments.Docx(), null, 5, categoryId: Guid.NewGuid());
        await ShouldFailAsync(teacher.PostContentAsync("/api/v1/ai/generate-questions", unknownCategory), HttpStatusCode.NotFound,
            "AI_TARGET_NOT_FOUND");
    }

    [Fact]
    public async Task Translation_CreatesANewDraft_AndNeverTouchesTheSource()
    {
        fixture.AiService.Reset();
        var testId = await fixture.SeedTestAsync([]);
        var teacher = await fixture.TeacherAsync();
        await ShouldFailAsync(teacher.PostAsync("/api/v1/ai/translate", new { testId, targetLanguage = "en" }), HttpStatusCode.BadRequest,
            "AI_TRANSLATION_SAME_LANGUAGE");
        var jobId = await AcceptedAsync(teacher.PostAsync("/api/v1/ai/translate", new { testId, targetLanguage = "ru" }), expectedUnits: 1);

        (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeTrue();
        var sent = fixture.AiService.Requests.Single();
        sent.Path.ShouldBe("/v1/jobs/translation");
        GuidPattern().Matches(sent.BodyText).Select(m => m.Value).ShouldAllBe(g => g == jobId.ToString("D"), "no database ids");
        var refs = JsonDocument.Parse(sent.Body).RootElement.GetProperty("questions").EnumerateArray()
            .Select(q => q.GetProperty("clientRef").GetString()!).ToList();
        refs.Count.ShouldBe(2);

        await CallbackAsync(new
        {
            jobId,
            type = "Translation",
            status = "Completed",
            result = new
            {
                questions = refs.Select((r, i) => new
                {
                    clientRef = r, type = "MultipleChoice", text = $"Вопрос {i + 1}", points = 50, difficulty = "Hard",
                    answerSource = "AiSuggested", confidence = 0.9,
                    options = new[] { new { text = "Верно", isCorrect = false }, new { text = "Неверно", isCorrect = true } },
                }).ToArray(),
            },
        });

        var translated = (await JobAsync(teacher, jobId)).GetProperty("result").GetProperty("questions")[0];
        translated.GetProperty("type").GetString().ShouldBe("SingleChoice", "the translation cannot change the type");
        translated.GetProperty("options")[0].GetProperty("isCorrect").GetBoolean().ShouldBeTrue("nor which option is correct");

        static object Question(int n) => new
        {
            type = "SingleChoice", text = $"Вопрос {n}", points = 1, aiConfidence = 0.9,
            options = new[] { new { text = "Верно", isCorrect = true }, new { text = "Неверно", isCorrect = false } },
        };
        await ShouldFailAsync((await fixture.OtherTeacherAsync()).PostAsync($"/api/v1/ai/jobs/{jobId}/translated-test",
            new { questions = new[] { Question(1) } }), HttpStatusCode.NotFound, "AI_JOB_NOT_FOUND");
        using var created = await teacher.PostAsync($"/api/v1/ai/jobs/{jobId}/translated-test",
            new { title = "Экзамен (RU)", questions = new[] { Question(1), Question(2) } });
        created.StatusCode.ShouldBe(HttpStatusCode.Created, await created.Content.ReadAsStringAsync(Ct));
        var copyId = (await ApiClient.JsonAsync(created)).GetProperty("id").GetGuid();

        await using var db = fixture.Database.AsSystem();
        var copy = await db.Tests.AsNoTracking().Include(t => t.Questions).SingleAsync(t => t.Id == copyId, Ct);
        copy.Status.ShouldBe(TestStatus.Draft);
        copy.Language.ShouldBe(Domain.Common.ContentLanguage.Ru);
        copy.Questions.Count.ShouldBe(2);
        copy.Questions.ShouldAllBe(q => q.Source == QuestionSource.AiTranslated);
        var source = await db.Tests.AsNoTracking().Include(t => t.Questions).SingleAsync(t => t.Id == testId, Ct);
        source.Status.ShouldBe(TestStatus.Published);
        source.Language.ShouldBe(Domain.Common.ContentLanguage.En);
        source.Questions.Select(q => q.Text).OrderBy(t => t, StringComparer.Ordinal).ShouldBe(["Q1", "Q2"]);
        (await db.AiJobs.SingleAsync(j => j.Id == jobId, Ct)).RequestJson.ShouldBeNull("the request body is erased when the job ends");
    }

    [Fact]
    public async Task QualityReview_StoresAReport_FromContentAndItemStatisticsOnly()
    {
        fixture.AiService.Reset();
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id], configure: s => s with { ShuffleOptions = false });
        await FinishAsync(client, testId);
        var teacher = await fixture.TeacherAsync();
        var jobId = await AcceptedAsync(teacher.PostAsync("/api/v1/ai/quality-review", new { testId }), expectedUnits: 1);
        using (var again = await teacher.PostAsync("/api/v1/ai/quality-review", new { testId }))
        {
            (await ApiClient.JsonAsync(again)).GetProperty("jobId").GetGuid().ShouldBe(jobId, "one pending review per test");
        }

        (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeTrue();
        var sent = fixture.AiService.Requests.Single();
        sent.Path.ShouldBe("/v1/jobs/quality-review");
        sent.BodyText.ShouldContain("\"itemStats\"");
        sent.BodyText.ShouldNotContain(student.UserName!, Case.Insensitive);
        GuidPattern().Matches(sent.BodyText).Select(m => m.Value).ShouldAllBe(g => g == jobId.ToString("D"));
        var questionRef = JsonDocument.Parse(sent.Body).RootElement.GetProperty("questions")[0].GetProperty("questionRef").GetString()!;

        await CallbackAsync(new
        {
            jobId,
            type = "QualityReview",
            status = "Completed",
            result = new
            {
                summary = "Two minor issues.",
                issues = new object[]
                {
                    new { questionRef, code = "LONGEST_OPTION_CORRECT", severity = "Medium",
                        message = "<script>alert(1)</script>The correct option is the longest.", suggestion = "Balance option lengths." },
                    new { code = "DIFFICULTY_IMBALANCE", severity = "Low", message = "All questions are easy." },
                },
            },
        });

        using var list = await teacher.GetAsync($"/api/v1/tests/{testId}/quality-reports");
        list.StatusCode.ShouldBe(HttpStatusCode.OK, await list.Content.ReadAsStringAsync(Ct));
        var report = (await ApiClient.JsonAsync(list))[0];
        var issues = report.GetProperty("issues");
        issues[0].GetProperty("questionId").GetGuid().ShouldBe(await QuestionIdAsync(testId));
        issues[0].GetProperty("message").GetString()!.ShouldNotContain("<script", Case.Insensitive);
        (issues[1].TryGetProperty("questionId", out var none) && none.ValueKind != JsonValueKind.Null).ShouldBeFalse("a test-wide issue");
        (await JobAsync(teacher, jobId)).GetProperty("reportIds")[0].GetGuid().ShouldBe(report.GetProperty("id").GetGuid());
        using var hidden = await (await fixture.OtherTeacherAsync()).GetAsync($"/api/v1/quality-reports/{report.GetProperty("id").GetGuid()}");
        hidden.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task EssayAssist_SendsNoPersonalData_AndTheTeacherConfirmsEachGrade()
    {
        fixture.AiService.Reset();
        var admin = await fixture.AdminAsync();
        await SetFeatureAsync(admin, FeatureNames.AiEssayAssist, true);
        try
        {
            var (student, client) = await fixture.NewStudentAsync();
            await fixture.SetFullNameAsync(student.Id, "Айгерім Нұрланқызы");
            var essay = new QuestionContent(QuestionType.Essay, "Объясните пористость", 5, AnswerKey: new EssayKey(300, "Определение — 3 балла"));
            var testId = await fixture.SeedTestAsync([student.Id], [essay]);
            var attemptId = await ExamApiFixture.StartAsync(client, testId);
            await ExamApiFixture.QuestionAsync(client, attemptId, 1);
            var text = $"Я Айгерім Нұрланқызы ({student.UserName}), почта aigerim@mail.kz, тел. +7 701 123 45 67, ИИН 990101300123. "
                + "Пористость — доля пор в породе.";
            using (var answer = await client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
                       new { answer = new { type = "essay", text } }))
            {
                answer.StatusCode.ShouldBe(HttpStatusCode.OK, await answer.Content.ReadAsStringAsync(Ct));
            }

            using (var submit = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit"))
            {
                submit.StatusCode.ShouldBe(HttpStatusCode.OK);
            }

            var teacher = await fixture.TeacherAsync();
            var questionId = await QuestionIdAsync(testId);
            var jobId = await AcceptedAsync(teacher.PostAsync("/api/v1/ai/essay-assist", new { testId, questionId }), expectedUnits: 1);
            (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeTrue();
            var sent = fixture.AiService.Requests.Single();
            sent.Path.ShouldBe("/v1/jobs/essay-assist");
            AssertScrubbed(sent.BodyText, student.UserName!, jobId);
            var essayRef = JsonDocument.Parse(sent.Body).RootElement.GetProperty("essays")[0].GetProperty("essayRef").GetString()!;

            await CallbackAsync(new
            {
                jobId,
                type = "EssayAssist",
                status = "Completed",
                result = new
                {
                    suggestions = new[]
                    {
                        new
                        {
                            essayRef, points = 3.3, justification = "Определение дано верно.",
                            rubricMatches = new[] { new { criterion = "Определение", points = 3, evidenceQuote = "доля пор в породе" } },
                            flags = LowAgreement,
                        },
                    },
                },
            });

            await AcceptSuggestionAsync(teacher, testId, attemptId);
        }
        finally
        {
            await SetFeatureAsync(admin, FeatureNames.AiEssayAssist, false);
        }
    }

    [Fact]
    public async Task CalculatedVariants_ProposeAValidatedDefinition_ThatThePreviewAccepts()
    {
        fixture.AiService.Reset();
        var numeric = new QuestionContent(QuestionType.Numeric, "Плотность образца массой 10 кг и объёмом 2 м³?", 1,
            AnswerKey: new NumericKey(5, 0.01m, "кг/м³"));
        var testId = await fixture.SeedTestAsync([], [numeric, ExamQuestions.SingleChoice("Q2")]);
        await using (var db = fixture.Database.AsSystem())
        {
            var choice = await db.Questions.Where(q => q.TestId == testId && q.Type == QuestionType.SingleChoice).Select(q => q.Id).SingleAsync(Ct);
            await ShouldFailAsync((await fixture.TeacherAsync()).PostAsync("/api/v1/ai/calculated-variants", new { questionId = choice }),
                HttpStatusCode.BadRequest, "AI_QUESTION_NOT_NUMERIC");
        }

        var teacher = await fixture.TeacherAsync();
        var questionId = await QuestionIdAsync(testId);
        var jobId = await AcceptedAsync(teacher.PostAsync("/api/v1/ai/calculated-variants", new { questionId }), expectedUnits: 1);
        (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeTrue();
        fixture.AiService.Requests.Single().Path.ShouldBe("/v1/jobs/calculated-variants");

        await CallbackAsync(new
        {
            jobId,
            type = "CalculatedVariants",
            status = "Completed",
            result = new
            {
                text = "Плотность образца массой {m} кг и объёмом {v} м³?",
                answerKey = new
                {
                    type = "calculated",
                    variables = new[]
                    {
                        new { name = "m", min = 5, max = 20, step = 1, decimals = 0 },
                        new { name = "v", min = 1, max = 4, step = 1, decimals = 0 },
                    },
                    formula = "m / v",
                    tolerance = new { type = "Absolute", value = 0.01 },
                    answerDecimals = 2,
                    unit = "кг/м³",
                },
            },
        });

        var result = (await JobAsync(teacher, jobId)).GetProperty("result");
        result.GetProperty("sourceQuestionId").GetGuid().ShouldBe(questionId);
        var definition = JsonNode.Parse(result.GetProperty("answerKey").GetRawText())!.AsObject();
        definition.Remove("type");
        using var preview = await teacher.PostAsync("/api/v1/questions/calculated/preview",
            new { definition, text = result.GetProperty("text").GetString(), samples = 3 });
        preview.StatusCode.ShouldBe(HttpStatusCode.OK, await preview.Content.ReadAsStringAsync(Ct));
    }

    [Fact]
    public async Task Quota_CountsUnits_AndReportsWhatRemains()
    {
        var admin = await fixture.AdminAsync();
        var teacher = await fixture.TeacherAsync();
        var testId = await fixture.SeedTestAsync([]);
        int remaining;
        using (var review = await teacher.PostAsync("/api/v1/ai/quality-review", new { testId }))
        {
            review.StatusCode.ShouldBe(HttpStatusCode.Accepted, await review.Content.ReadAsStringAsync(Ct));
            remaining = int.Parse(review.Headers.GetValues(RemainingHeader).Single(), System.Globalization.CultureInfo.InvariantCulture);
        }

        var used = 100 - remaining;
        try
        {
            await SetQuotaAsync(admin, used + 1);
            using (var form = GenerationForm(TestDocuments.Docx(), await fixture.SeedDraftTestAsync(), 20))
            {
                await ShouldFailAsync(teacher.PostContentAsync("/api/v1/ai/generate-questions", form), HttpStatusCode.TooManyRequests,
                    "AI_QUOTA_INSUFFICIENT");
            }

            await SetQuotaAsync(admin, used);
            using var exceeded = await teacher.PostAsync("/api/v1/ai/translate", new { testId, targetLanguage = "kk" });
            exceeded.StatusCode.ShouldBe(HttpStatusCode.TooManyRequests);
            exceeded.Headers.GetValues(RemainingHeader).Single().ShouldBe("0");
            (await ApiClient.JsonAsync(exceeded)).GetProperty("code").GetString().ShouldBe("AI_QUOTA_EXCEEDED");
        }
        finally
        {
            await SetQuotaAsync(admin, null);
        }
    }

    private async Task AcceptSuggestionAsync(ApiClient teacher, Guid testId, Guid attemptId)
    {
        using var list = await teacher.GetAsync($"/api/v1/tests/{testId}/essay-suggestions");
        list.StatusCode.ShouldBe(HttpStatusCode.OK, await list.Content.ReadAsStringAsync(Ct));
        var suggestion = (await ApiClient.JsonAsync(list))[0];
        suggestion.GetProperty("suggestedPoints").GetDecimal().ShouldBe(3.5m, "clamped and rounded to half points");
        suggestion.GetProperty("flags")[0].GetString().ShouldBe("LOW_AGREEMENT");
        var id = suggestion.GetProperty("id").GetGuid();

        await using (var before = fixture.Database.AsSystem())
        {
            (await before.AttemptQuestions.SingleAsync(q => q.AttemptId == attemptId, Ct)).ManuallyGraded
                .ShouldBeFalse("a suggestion grades nothing by itself");
        }

        using (var accepted = await teacher.PostAsync($"/api/v1/essay-suggestions/{id}/accept", new { points = 4, comment = "Хорошо" }))
        {
            accepted.StatusCode.ShouldBe(HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync(Ct));
        }

        await ShouldFailAsync(teacher.PostAsync($"/api/v1/essay-suggestions/{id}/accept", new { }), HttpStatusCode.Conflict,
            "ESSAY_SUGGESTION_ALREADY_ACCEPTED");
        await using var db = fixture.Database.AsSystem();
        var graded = await db.AttemptQuestions.SingleAsync(q => q.AttemptId == attemptId, Ct);
        graded.PointsAwarded.ShouldBe(4m);
        graded.ManuallyGraded.ShouldBeTrue();
        graded.TeacherComment.ShouldBe("Хорошо", "the teacher's comment, never the AI justification");
    }

    private static void AssertScrubbed(string body, string userName, Guid jobId)
    {
        foreach (var secret in new[] { "Айгерім", "Нұрланқызы", userName, "aigerim@mail.kz", "990101300123", "701 123" })
        {
            body.ShouldNotContain(secret, Case.Insensitive);
        }

        body.ShouldContain("[NAME]");
        body.ShouldContain("[EMAIL]");
        body.ShouldContain("[IIN]");
        body.ShouldContain("[PHONE]");
        body.ShouldContain("Пористость — доля пор в породе.");
        GuidPattern().Matches(body).Select(m => m.Value).ShouldAllBe(g => g == jobId.ToString("D"), "only the shared job id");
    }

    private async Task<Guid> QuestionIdAsync(Guid testId)
    {
        await using var db = fixture.Database.AsSystem();
        return await db.Questions.Where(q => q.TestId == testId).OrderBy(q => q.OrderIndex).Select(q => q.Id).FirstAsync(Ct);
    }

    private static async Task FinishAsync(ApiClient student, Guid testId)
    {
        var attemptId = await ExamApiFixture.StartAsync(student, testId);
        using var submit = await student.PostAsync($"/api/v1/me/attempts/{attemptId}/submit");
        submit.StatusCode.ShouldBe(HttpStatusCode.OK, await submit.Content.ReadAsStringAsync(Ct));
    }

    private async Task CallbackAsync(object body)
    {
        using var callback = await fixture.SendCallbackAsync(fixture.SignCallback(body));
        callback.StatusCode.ShouldBe(HttpStatusCode.OK, await callback.Content.ReadAsStringAsync(Ct));
    }

    private static async Task<JsonElement> JobAsync(ApiClient teacher, Guid jobId)
    {
        using var response = await teacher.GetAsync($"/api/v1/ai/jobs/{jobId}");
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
        return await ApiClient.JsonAsync(response);
    }

    private static async Task<Guid> AcceptedAsync(Task<HttpResponseMessage> request, int expectedUnits)
    {
        using var response = await request;
        response.StatusCode.ShouldBe(HttpStatusCode.Accepted, await response.Content.ReadAsStringAsync(Ct));
        response.Headers.Contains(RemainingHeader).ShouldBeTrue();
        var body = await ApiClient.JsonAsync(response);
        body.GetProperty("quotaUnits").GetInt32().ShouldBe(expectedUnits);
        return body.GetProperty("jobId").GetGuid();
    }

    private static async Task ShouldBeDisabledAsync(Task<HttpResponseMessage> request, string what)
    {
        using var response = await request;
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, what);
        (await ApiClient.JsonAsync(response)).GetProperty("code").GetString().ShouldBe(FeatureNames.DisabledCode, what);
    }

    private static async Task ShouldFailAsync(Task<HttpResponseMessage> request, HttpStatusCode status, string code)
    {
        using var response = await request;
        response.StatusCode.ShouldBe(status, await response.Content.ReadAsStringAsync(Ct));
        (await ApiClient.JsonAsync(response)).GetProperty("code").GetString().ShouldBe(code);
    }

    private static async Task SetFeatureAsync(ApiClient admin, string name, bool enabled)
    {
        using var response = await admin.PutAsync($"/api/v1/admin/features/{name}", new { enabled });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
    }

    private static async Task SetQuotaAsync(ApiClient admin, int? limit)
    {
        using var response = await admin.PutAsync($"/api/v1/admin/settings/{SettingKeys.AiDailyQuotaPerTeacher}",
            new { value = limit?.ToString(System.Globalization.CultureInfo.InvariantCulture) });
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync(Ct));
    }

    private static MultipartFormDataContent GenerationForm(byte[] file, Guid? testId, int count, string? topicHint = null,
        Guid? categoryId = null)
    {
        var form = new MultipartFormDataContent();
        var part = new ByteArrayContent(file);
        part.Headers.ContentType = new("application/octet-stream");
        form.Add(part, "file", "Лекция.docx");
        if (testId is { } id)
        {
            form.Add(new StringContent(id.ToString()), "testId");
        }

        if (categoryId is { } category)
        {
            form.Add(new StringContent(category.ToString()), "bankCategoryId");
        }

        form.Add(new StringContent(count.ToString(System.Globalization.CultureInfo.InvariantCulture)), "count");
        form.Add(new StringContent("SingleChoice"), "types");
        form.Add(new StringContent("TrueFalse"), "types");
        form.Add(new StringContent("""{"easy":20,"medium":50,"hard":30}"""), "difficultyMix");
        form.Add(new StringContent("ru"), "language");
        if (topicHint is not null)
        {
            form.Add(new StringContent(topicHint), "topicHint");
        }

        return form;
    }

    [GeneratedRegex("[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}", RegexOptions.None, 1000)]
    private static partial Regex GuidPattern();
}
