using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Http.Metadata;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using SkiaSharp;

namespace ApecShield.IntegrationTests.Security;

/// <summary>
/// Backend prompt 08 §6 / spec §10 #06: generated from the route table. Every endpoint with an id in its route is
/// called with ids owned by another teacher (and another student's attempt); the answer must be 404, never data,
/// 403 or a change. Admin endpoints are global by design and excluded. A new route whose id kind is unknown fails the test.
/// </summary>
public sealed class IdorTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private static readonly string[] IdorTags = ["idor"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task EveryIdRoute_Returns404_ToAnotherTeacherOrStudent()
    {
        var ids = await SeedOwnedResourcesAsync();
        var (_, otherStudent) = await fixture.NewStudentAsync();
        var otherTeacher = await fixture.OtherTeacherAsync();
        var checkedRoutes = new List<string>();
        var failures = new List<string>();

        foreach (var endpoint in IdEndpoints())
        {
            var url = Url(endpoint.RoutePattern, ids, failures);
            if (url is null)
            {
                continue;
            }

            var method = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()!.HttpMethods[0];
            foreach (var caller in Callers(endpoint, otherTeacher, otherStudent))
            {
                using var response = await caller.SendAsync(Request(method, url, ids));
                var body = await response.Content.ReadAsStringAsync(Ct);
                checkedRoutes.Add($"{method} {endpoint.RoutePattern.RawText}");
                if (response.StatusCode != HttpStatusCode.NotFound)
                {
                    failures.Add($"{method} {url}: {(int)response.StatusCode} {body}");
                }
            }
        }

        failures.ShouldBeEmpty();
        checkedRoutes.Count.ShouldBeGreaterThan(40, "the sweep must cover the id routes of the API");
        await OwnedResourcesAreUnchangedAsync(ids);
    }

    /// <summary>
    /// Robustness companion of the sweep: an empty JSON object sent by the owner (or the Admin) to every JSON endpoint
    /// is refused as a client error with a problem document, never a 500 that would log a stack trace.
    /// </summary>
    [Fact]
    public async Task EmptyJsonBodies_AreClientErrors_NeverServerErrors()
    {
        var ids = await SeedOwnedResourcesAsync();
        var callers = new Dictionary<string, ApiClient>(StringComparer.Ordinal)
        {
            ["AdminOnly"] = await fixture.CreateAdminSessionAsync("idor.admin"),
            ["TeacherOnly"] = await fixture.TeacherAsync(),
            ["StudentOnly"] = (await fixture.NewStudentAsync()).Client,
            ["Anonymous"] = await fixture.NewClientAsync(),
            // Session endpoints (logout, MFA set-up, password change) act on a throwaway session, not the fixture's teacher.
            ["Session"] = (await fixture.CreateTeacherSessionAsync("idor.throwaway")).Client,
        };
        var failures = new List<string>();
        var jsonEndpoints = fixture.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.Metadata.GetMetadata<IAcceptsMetadata>() is { } accepts && accepts.ContentTypes.Contains("application/json"))
            .ToList();

        foreach (var endpoint in jsonEndpoints)
        {
            var caller = Caller(endpoint, callers);
            var url = Url(endpoint.RoutePattern, ids, [], unknownIdsAreRandom: true);
            var method = endpoint.Metadata.GetMetadata<IHttpMethodMetadata>()?.HttpMethods[0] ?? "POST";
            using var request = new HttpRequestMessage(new HttpMethod(method), url) { Content = JsonContent.Create(new { }) };
            using var response = await caller.SendAsync(request);
            if ((int)response.StatusCode >= 500 || response.Content.Headers.ContentType?.MediaType is not ("application/problem+json" or "application/json"))
            {
                failures.Add($"{method} {url}: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync(Ct)}");
            }
        }

        failures.ShouldBeEmpty();
        jsonEndpoints.Count.ShouldBeGreaterThan(30);
    }

    private static ApiClient Caller(RouteEndpoint endpoint, Dictionary<string, ApiClient> callers)
    {
        if (endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null)
        {
            return callers["Anonymous"];
        }

        if (endpoint.RoutePattern.RawText?.StartsWith("/api/v1/auth/", StringComparison.Ordinal) == true)
        {
            return callers["Session"];
        }

        return Policies(endpoint).Select(p => callers.GetValueOrDefault(p)).FirstOrDefault(c => c is not null) ?? callers["TeacherOnly"];
    }

    /// <summary>Teacher A owns the module, test, question, image, attempt (of student S), AI job and integrity report.</summary>
    private async Task<Dictionary<string, Guid>> SeedOwnedResourcesAsync()
    {
        var (student, studentClient) = await fixture.NewStudentAsync();
        // A quiz shows its review right after submitting, so the student can appeal at once (BE13).
        var testId = await fixture.SeedTestAsync([student.Id],
            [ExamQuestions.SingleChoice("Q1"), ExamQuestions.AllTypes()[^1]],
            s => s with { Kind = ApecShield.Domain.Tests.TestKind.Quiz, ResultVisibility = ApecShield.Domain.Tests.ResultVisibility.ScoreAndReview });
        var attemptId = await ExamApiFixture.StartAsync(studentClient, testId);
        using (var submit = await studentClient.PostAsync($"/api/v1/me/attempts/{attemptId}/submit"))
        {
            submit.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await using var db = fixture.Database.AsSystem();
        var test = await db.Tests.AsNoTracking().Include(t => t.Questions).SingleAsync(t => t.Id == testId, Ct);
        var teacher = await fixture.TeacherAsync();
        var (jobId, reportId) = await AnalysedAttemptAsync(teacher, attemptId);
        var (categoryId, bankQuestionId) = await BankAsync(teacher);
        var (sessionId, overrideId) = await SessionAndOverrideAsync(teacher, testId, student.Id);
        var (appealId, documentId) = await AppealAndDocumentAsync(teacher, studentClient, testId, attemptId, test.Questions[0].Id);
        return new Dictionary<string, Guid>(StringComparer.Ordinal)
        {
            ["category"] = categoryId,
            ["bankQuestion"] = bankQuestionId,
            ["rule"] = await DrawRuleAsync(teacher, test.ModuleId, categoryId),
            ["module"] = test.ModuleId,
            ["test"] = testId,
            ["question"] = test.Questions[0].Id,
            ["attempt"] = attemptId,
            ["student"] = student.Id,
            ["file"] = await UploadImageAsync(teacher),
            ["job"] = jobId,
            ["report"] = reportId,
            ["session"] = sessionId,
            ["override"] = overrideId,
            ["appeal"] = appealId,
            ["document"] = documentId,
            ["notification"] = await NotificationAsync(db, student.Id),
            ["qualityReport"] = await QualityReportAsync(db, testId, jobId),
            ["essaySuggestion"] = await EssaySuggestionAsync(db, testId, attemptId, test.Questions[0].Id, jobId),
        };
    }

    /// <summary>BE15 (F23): a stored quality report of the owned test (written as the AI result applier would).</summary>
    private async Task<Guid> QualityReportAsync(ApecShield.Infrastructure.Persistence.ApecShieldDbContext db, Guid testId, Guid jobId)
    {
        var report = ApecShield.Domain.Ai.QualityReport.Create(testId, "[]", 0, "No issues.", ApecShield.Domain.Common.ContentLanguage.En,
            null, jobId, fixture.Time.GetUtcNow());
        db.QualityReports.Add(report);
        await db.SaveChangesAsync(Ct);
        return report.Id;
    }

    /// <summary>BE15 (F24): an essay suggestion nobody accepted yet.</summary>
    private async Task<Guid> EssaySuggestionAsync(ApecShield.Infrastructure.Persistence.ApecShieldDbContext db, Guid testId, Guid attemptId,
        Guid questionId, Guid jobId)
    {
        var suggestion = ApecShield.Domain.Ai.EssaySuggestion.Create(testId, attemptId, questionId, 0.5m, 1, "Partly right.", "[]", null,
            jobId, fixture.Time.GetUtcNow());
        db.EssaySuggestions.Add(suggestion);
        await db.SaveChangesAsync(Ct);
        return suggestion.Id;
    }

    /// <summary>BE14 (F16): an unread in-app notification of the student (written as the outbox dispatcher would).</summary>
    private async Task<Guid> NotificationAsync(ApecShield.Infrastructure.Persistence.ApecShieldDbContext db, Guid studentId)
    {
        var notification = ApecShield.Domain.Notifications.Notification.Create(studentId, "GradesPublished", "{}", Guid.NewGuid(), fixture.Time.GetUtcNow());
        db.Notifications.Add(notification);
        await db.SaveChangesAsync(Ct);
        return notification.Id;
    }

    /// <summary>BE13: the student's open appeal on the first question and an exam record sheet issued by teacher A.</summary>
    private async Task<(Guid AppealId, Guid DocumentId)> AppealAndDocumentAsync(ApiClient teacher, ApiClient student, Guid testId,
        Guid attemptId, Guid questionId)
    {
        using var appeal = await student.PostAsync($"/api/v1/me/attempts/{attemptId}/appeals",
            new { questionId, text = "The answer key looks wrong to me, please check it." });
        appeal.StatusCode.ShouldBe(HttpStatusCode.OK, await appeal.Content.ReadAsStringAsync(Ct));
        using var document = await teacher.PostAsync($"/api/v1/tests/{testId}/documents/exam-record?lang=kk");
        document.StatusCode.ShouldBe(HttpStatusCode.OK, await document.Content.ReadAsStringAsync(Ct));
        await using var db = fixture.Database.AsSystem();
        return ((await ApiClient.JsonAsync(appeal)).GetProperty("id").GetGuid(),
            await db.IssuedDocuments.Where(d => d.TestId == testId).OrderByDescending(d => d.IssuedAt).Select(d => d.Id).FirstAsync(Ct));
    }

    /// <summary>BE12: a classroom session of the test and a per-student override.</summary>
    private static async Task<(Guid SessionId, Guid OverrideId)> SessionAndOverrideAsync(ApiClient teacher, Guid testId, Guid studentId)
    {
        using var session = await teacher.PostAsync($"/api/v1/tests/{testId}/sessions", new { room = "Lab 2", requireSession = false });
        session.StatusCode.ShouldBe(HttpStatusCode.Created, await session.Content.ReadAsStringAsync(Ct));
        using var exception = await teacher.PostAsync($"/api/v1/tests/{testId}/overrides",
            new { reason = "Medical leave", studentId, durationMinutes = 50 });
        exception.StatusCode.ShouldBe(HttpStatusCode.Created, await exception.Content.ReadAsStringAsync(Ct));
        return ((await ApiClient.JsonAsync(session)).GetProperty("id").GetGuid(),
            (await ApiClient.JsonAsync(exception)).GetProperty("id").GetGuid());
    }

    private async Task<(Guid JobId, Guid ReportId)> AnalysedAttemptAsync(ApiClient teacher, Guid attemptId)
    {
        using var accepted = await teacher.PostAsync($"/api/v1/ai/analysis/attempts/{attemptId}");
        accepted.StatusCode.ShouldBe(HttpStatusCode.Accepted);
        var jobId = (await ApiClient.JsonAsync(accepted)).GetProperty("jobId").GetGuid();
        (await fixture.AiJobs.DispatchAsync(jobId, Ct)).ShouldBeTrue();
        using var callback = await fixture.SendCallbackAsync(fixture.SignCallback(new
        {
            jobId,
            type = "AttemptAnalysis",
            status = "Completed",
            result = new { riskScore = 10, riskLevel = "Low", signals = Array.Empty<object>(), summary = "Nothing unusual." },
        }));
        callback.StatusCode.ShouldBe(HttpStatusCode.OK);
        await using var db = fixture.Database.AsSystem();
        return (jobId, await db.IntegrityReports.Where(r => r.SourceJobId == jobId).Select(r => r.Id).SingleAsync(Ct));
    }

    /// <summary>Teacher A's bank: one category with one question (BE10).</summary>
    private static async Task<(Guid CategoryId, Guid QuestionId)> BankAsync(ApiClient teacher)
    {
        using var category = await teacher.PostAsync("/api/v1/bank/categories", new { name = $"IDOR bank {Guid.NewGuid():N}" });
        category.StatusCode.ShouldBe(HttpStatusCode.Created);
        var categoryId = (await ApiClient.JsonAsync(category)).GetProperty("id").GetGuid();
        using var question = await teacher.PostAsync("/api/v1/bank/questions", new { categoryId, question = BankQuestion(), tags = IdorTags });
        question.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (categoryId, (await ApiClient.JsonAsync(question)).GetProperty("id").GetGuid());
    }

    /// <summary>A draft test of teacher A with one draw rule (the seeded test is published, so it cannot take rules).</summary>
    private async Task<Guid> DrawRuleAsync(ApiClient teacher, Guid moduleId, Guid categoryId)
    {
        var now = fixture.Time.GetUtcNow();
        using var test = await teacher.PostAsync($"/api/v1/modules/{moduleId}/tests",
            new { title = "Draw rules", availableFrom = now.AddHours(1), availableUntil = now.AddDays(2) });
        test.StatusCode.ShouldBe(HttpStatusCode.Created);
        var testId = (await ApiClient.JsonAsync(test)).GetProperty("id").GetGuid();
        using var rule = await teacher.PostAsync($"/api/v1/tests/{testId}/draw-rules", new { categoryId, count = 1 });
        rule.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await ApiClient.JsonAsync(rule)).GetProperty("id").GetGuid();
    }

    private static object BankQuestion() => new
    {
        type = "SingleChoice",
        text = "Porosity is?",
        points = 1,
        options = new[] { new { text = "Pore fraction", isCorrect = true }, new { text = "Mass", isCorrect = false } },
    };

    private static async Task<Guid> UploadImageAsync(ApiClient teacher)
    {
        using var bitmap = new SKBitmap(8, 8);
        bitmap.Erase(SKColors.SteelBlue);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(data.ToArray());
        file.Headers.ContentType = new("image/png");
        content.Add(file, "file", "diagram.png");
        content.Add(new StringContent("true"), "rightsConfirmed");
        using var response = await teacher.PostContentAsync("/api/v1/files/question-images", content);
        response.StatusCode.ShouldBe(HttpStatusCode.Created);
        return (await ApiClient.JsonAsync(response)).GetProperty("id").GetGuid();
    }

    private async Task OwnedResourcesAreUnchangedAsync(Dictionary<string, Guid> ids)
    {
        await using var db = fixture.Database.AsSystem();
        (await db.Modules.SingleAsync(m => m.Id == ids["module"], Ct)).IsArchived.ShouldBeFalse("not deleted or archived");
        var test = await db.Tests.AsNoTracking().Include(t => t.Questions).SingleAsync(t => t.Id == ids["test"], Ct);
        test.Questions.Count.ShouldBe(2);
        var bankQuestion = await db.BankQuestions.AsNoTracking().SingleAsync(q => q.Id == ids["bankQuestion"], Ct);
        bankQuestion.IsArchived.ShouldBeFalse();
        bankQuestion.CurrentVersionNo.ShouldBe(1);
        (await db.QuestionBankCategories.AnyAsync(c => c.Id == ids["category"], Ct)).ShouldBeTrue();
        (await db.BankShares.AnyAsync(s => s.CategoryId == ids["category"], Ct)).ShouldBeFalse();
        (await db.TestDrawRules.AnyAsync(r => r.Id == ids["rule"], Ct)).ShouldBeTrue();
        var attempt = await fixture.AttemptAsync(ids["attempt"]);
        attempt.RestoreCount.ShouldBe(0);
        attempt.PendingExtraMinutes.ShouldBe(0);
        attempt.CheatingSuspected.ShouldBeFalse();
        (await db.Appeals.SingleAsync(a => a.Id == ids["appeal"], Ct)).Status.ShouldBe(ApecShield.Domain.Appeals.AppealStatus.Open);
        (await db.Notifications.SingleAsync(n => n.Id == ids["notification"], Ct)).ReadAt.ShouldBeNull("not marked read by another user");
        (await db.EssaySuggestions.SingleAsync(s => s.Id == ids["essaySuggestion"], Ct)).AcceptedAt.ShouldBeNull("not accepted by another teacher");
        (await db.ModuleCollaborators.AnyAsync(c => c.ModuleId == ids["module"], Ct)).ShouldBeFalse();
        (await db.GradebookItems.AnyAsync(i => i.ModuleId == ids["module"], Ct)).ShouldBeFalse();
        (await db.GradeAdjustments.AnyAsync(a => a.ModuleId == ids["module"], Ct)).ShouldBeFalse();
    }

    private IEnumerable<RouteEndpoint> IdEndpoints() =>
        fixture.Factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(e => e.RoutePattern.Parameters.Any(p => p.ParameterPolicies.Any(c => string.Equals(c.Content, "guid", StringComparison.Ordinal))))
            .Where(e => e.Metadata.GetMetadata<IAllowAnonymous>() is null)
            .Where(e => !Policies(e).Contains("AdminOnly"))
            .OrderBy(e => e.RoutePattern.RawText, StringComparer.Ordinal);

    private static List<string> Policies(Endpoint endpoint) =>
        endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Select(a => a.Policy ?? string.Empty).ToList();

    private static IEnumerable<ApiClient> Callers(Endpoint endpoint, ApiClient otherTeacher, ApiClient otherStudent)
    {
        var policies = Policies(endpoint);
        if (!policies.Contains("StudentOnly"))
        {
            yield return otherTeacher;
        }

        if (!policies.Contains("TeacherOnly"))
        {
            yield return otherStudent;
        }
    }

    /// <summary>Builds the URL; the id kind comes from the parameter name or, for <c>{id}</c>, the segment before it.</summary>
    private static string? Url(RoutePattern pattern, Dictionary<string, Guid> ids, List<string> failures,
        bool unknownIdsAreRandom = false)
    {
        var url = new StringBuilder();
        string? previous = null;
        foreach (var segment in pattern.PathSegments)
        {
            url.Append('/');
            foreach (var part in segment.Parts)
            {
                switch (part)
                {
                    case RoutePatternLiteralPart literal:
                        url.Append(literal.Content);
                        previous = literal.Content;
                        break;
                    case RoutePatternParameterPart { Name: "position" or "versionNo" }:
                        url.Append('1');
                        break;
                    case RoutePatternParameterPart parameter when Kind(parameter.Name, previous) is { } kind && ids.TryGetValue(kind, out var id):
                        url.Append(id);
                        break;
                    case RoutePatternParameterPart when unknownIdsAreRandom:
                        url.Append(Guid.NewGuid());
                        break;
                    case RoutePatternParameterPart parameter:
                        failures.Add($"{pattern.RawText}: unknown id kind for '{{{parameter.Name}}}' — add it to the IDOR sweep");
                        return null;
                }
            }
        }

        return url.ToString();
    }

    private static string? Kind(string parameter, string? previousLiteral) => parameter switch
    {
        "testId" => "test",
        "moduleId" => "module",
        "questionId" => "question",
        "studentId" => "student",
        "ruleId" => "rule",
        "teacherId" => "student",
        "sessionId" => "session",
        "overrideId" => "override",
        "id" => previousLiteral switch
        {
            "categories" => "category",
            "questions" => "bankQuestion",
            "modules" => "module",
            "tests" => "test",
            "attempts" => "attempt",
            "jobs" => "job",
            "integrity-reports" => "report",
            "files" => "file",
            "appeals" => "appeal",
            "documents" => "document",
            "notifications" => "notification",
            "quality-reports" => "qualityReport",
            "essay-suggestions" => "essaySuggestion",
            _ => null,
        },
        _ => null,
    };

    /// <summary>A valid body for each endpoint that takes one, so the only possible refusal is the ownership check.</summary>
    private HttpRequestMessage Request(string method, string url, Dictionary<string, Guid> ids)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method is not ("POST" or "PUT" or "PATCH"))
        {
            return request;
        }

        if (url.EndsWith("/beacon", StringComparison.Ordinal))
        {
            request.Headers.Add("Sec-Fetch-Site", "same-origin"); // what a browser sends with navigator.sendBeacon
            request.Content = new StringContent(
                JsonSerializer.Serialize(new { attemptId = ids["attempt"], clientTimestamp = fixture.Time.GetUtcNow() }),
                Encoding.UTF8, "text/plain");
            return request;
        }

        request.Content = JsonContent.Create(Body(url, ids) ?? new { });
        return request;
    }

    private object? Body(string url, Dictionary<string, Guid> ids)
    {
        const string reason = "Fire alarm in the exam room";
        var question = new
        {
            type = "SingleChoice",
            text = "Porosity is?",
            points = 1,
            options = new[] { new { text = "Pore fraction", isCorrect = true }, new { text = "Mass", isCorrect = false } },
        };
        var now = fixture.Time.GetUtcNow();
        var test = new { title = "Midterm", availableFrom = now.AddHours(1), availableUntil = now.AddDays(2) };
        return Suffix(url) switch
        {
            "integrity-verdict" => new { verdict = "Confirmed", note = "copied" },
            "answer" => new { answer = new { type = "singleChoice", optionId = Guid.NewGuid() }, clientSentAt = now },
            "violations" => new { type = "TabHidden", clientTimestamp = now },
            "add-time" or "add-time-all" => new { minutes = 5, reason },
            "force-end" => new { reason },
            "grade" => new { items = new[] { new { questionId = ids["question"], points = 1 } } },
            "restore" => new { mode = "GrantNewAttempt", extraMinutes = 0, reason },
            "students" => new { studentIds = new[] { ids["student"] } },
            "add-group" or "sync-group" => new { groupId = Guid.NewGuid() },
            "questions" => question,
            "bulk" => new { questions = new[] { question } },
            "reorder" => new { questionIds = new[] { ids["question"] } },
            "tests" => test,
            "move" => new { parentId = (Guid?)null },
            "shares" => new { teacherId = Guid.NewGuid(), role = "Editor" },
            "draw-rules" => new { categoryId = ids["category"], count = 1 },
            "from-bank" => new { bankQuestionIds = new[] { ids["bankQuestion"] } },
            "save-to-bank" => new { categoryId = ids["category"] },
            "sessions" => new { room = "Lab 3", requireSession = false },
            "overrides" => new { reason, studentId = ids["student"], durationMinutes = 55 },
            "appeals" => new { questionId = ids["question"], text = "The answer key looks wrong to me, please check it." },
            "collaborators" => new { teacherId = Guid.NewGuid(), role = "Viewer" },
            "items" => new { items = new[] { new { testId = ids["test"], weight = 100 } } },
            "accept-for-all" => new { questionId = ids["question"], reply = "Ambiguous wording" },
            "resolve" => new { decision = "Accept", reply = "Agreed" },
            "translated-test" => new { title = "Copy", questions = new[] { question } },
            "accept" => new { points = 1, comment = "Fine" },
            _ when url.Contains("/collaborators/", StringComparison.Ordinal) => new { role = "Viewer" },
            _ when url.Contains("/gradebook/", StringComparison.Ordinal) => new { adjustedPercent = 99, comment = "Oral exam" },
            _ when url.EndsWith(ids["override"].ToString(), StringComparison.Ordinal) =>
                new { reason, studentId = ids["student"], durationMinutes = 55 },
            _ when url.EndsWith(ids["category"].ToString(), StringComparison.Ordinal) => new { name = "Renamed" },
            _ when url.EndsWith(ids["bankQuestion"].ToString(), StringComparison.Ordinal) =>
                new { categoryId = ids["category"], question = BankQuestion(), rowVersion = "AAAAAAAAAAA=" },
            _ when url.EndsWith(ids["rule"].ToString(), StringComparison.Ordinal) => new { categoryId = ids["category"], count = 1 },
            _ when url.EndsWith(ids["question"].ToString(), StringComparison.Ordinal) => question,
            _ when url.EndsWith(ids["test"].ToString(), StringComparison.Ordinal) => test,
            _ when url.EndsWith(ids["module"].ToString(), StringComparison.Ordinal) => new { subjectName = "Drilling", code = "DR-1" },
            _ => null,
        };
    }

    private static string Suffix(string url) => url[(url.LastIndexOf('/') + 1)..];
}
