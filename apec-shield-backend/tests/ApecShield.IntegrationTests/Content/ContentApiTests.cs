using System.Net;
using System.Net.Http.Headers;
using ApecShield.IntegrationTests.Infrastructure;
using SkiaSharp;

namespace ApecShield.IntegrationTests.Content;

/// <summary>Modules, tests, questions and images (backend prompt 04 acceptance criteria).</summary>
public sealed class ContentApiTests(ContentApiFixture fixture) : IClassFixture<ContentApiFixture>
{
    private ApiClient A => fixture.TeacherA;

    [Fact]
    public async Task ForeignTeacher_Gets404OnEveryRoute()
    {
        var (moduleId, testId, questionId) = await CreateContentAsync("PET-404");
        var fileId = await UploadImageAsync(A);
        var b = fixture.TeacherB;

        var requests = new List<Func<Task<HttpResponseMessage>>>
        {
            () => b.GetAsync($"/api/v1/modules/{moduleId}"),
            () => b.SendAsync(Put($"/api/v1/modules/{moduleId}", new { subjectName = "x", code = "X1", rowVersion = "AAAAAAAAAAA=" })),
            () => b.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/modules/{moduleId}")),
            () => b.PostAsync($"/api/v1/modules/{moduleId}/restore"),
            () => b.GetAsync($"/api/v1/modules/{moduleId}/students"),
            () => b.PostAsync($"/api/v1/modules/{moduleId}/students", new { studentIds = new[] { fixture.Student.Id } }),
            () => b.PostAsync($"/api/v1/modules/{moduleId}/students/add-group", new { groupId = Guid.NewGuid() }),
            () => b.PostAsync($"/api/v1/modules/{moduleId}/students/sync-group", new { groupId = Guid.NewGuid() }),
            () => b.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/modules/{moduleId}/students/{fixture.Student.Id}")),
            () => b.GetAsync($"/api/v1/modules/{moduleId}/tests"),
            () => b.PostAsync($"/api/v1/modules/{moduleId}/tests", NewTest("Foreign")),
            () => b.GetAsync($"/api/v1/tests/{testId}"),
            () => b.SendAsync(Put($"/api/v1/tests/{testId}", NewTest("x", "AAAAAAAAAAA="))),
            () => b.PostAsync($"/api/v1/tests/{testId}/publish"),
            () => b.PostAsync($"/api/v1/tests/{testId}/unpublish"),
            () => b.PostAsync($"/api/v1/tests/{testId}/close"),
            () => b.PostAsync($"/api/v1/tests/{testId}/reopen"),
            () => b.PostAsync($"/api/v1/tests/{testId}/archive"),
            () => b.PostAsync($"/api/v1/tests/{testId}/duplicate", new { }),
            () => b.GetAsync($"/api/v1/tests/{testId}/preview"),
            () => b.GetAsync($"/api/v1/tests/{testId}/questions"),
            () => b.PostAsync($"/api/v1/tests/{testId}/questions", TrueFalse("x")),
            () => b.SendAsync(Put($"/api/v1/tests/{testId}/questions/reorder", new { questionIds = new[] { questionId } })),
            () => b.PostAsync($"/api/v1/tests/{testId}/questions/bulk", new { questions = new[] { TrueFalse("x") } }),
            () => b.GetAsync($"/api/v1/tests/{testId}/questions/{questionId}"),
            () => b.SendAsync(Put($"/api/v1/tests/{testId}/questions/{questionId}", TrueFalse("x", "AAAAAAAAAAA="))),
            () => b.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/tests/{testId}/questions/{questionId}")),
            () => b.GetAsync($"/api/v1/files/{fileId}"),
        };

        foreach (var send in requests)
        {
            using var response = await send();
            response.StatusCode.ShouldBe(HttpStatusCode.NotFound, await DescribeAsync(response));
        }

        // Nothing was changed by the attempts above.
        using var check = await A.GetAsync($"/api/v1/tests/{testId}/questions");
        (await ApiClient.JsonAsync(check)).GetArrayLength().ShouldBe(1);
    }

    [Fact]
    public async Task Xss_IsRemovedOnSave()
    {
        var (_, testId, _) = await CreateContentAsync("PET-XSS");

        using var created = await A.PostAsync($"/api/v1/tests/{testId}/questions", new
        {
            type = "SingleChoice",
            text = "<p>Pick</p><img src=x onerror=alert(1)><a href=\"javascript:alert(1)\">link</a>",
            points = 1,
            options = new[]
            {
                new { text = "<b onclick=alert(1)>A</b>", isCorrect = true },
                new { text = "<script>alert(1)</script>B", isCorrect = false },
            },
        });

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var json = (await created.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ToLowerInvariant();
        json.ShouldNotContain("onerror");
        json.ShouldNotContain("javascript:");
        json.ShouldNotContain("onclick");
        json.ShouldNotContain("<script");
        json.ShouldNotContain("<img");
        json.ShouldContain("<p>pick</p>");
    }

    [Fact]
    public async Task RenamedExecutable_IsRejected()
    {
        using var response = await UploadAsync(A, [0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00, 0x00, 0x00, 0x04, 0x00], "photo.png");

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ApiClient.JsonAsync(response)).GetProperty("code").GetString().ShouldBe("FILE_TYPE_NOT_ALLOWED");
    }

    [Fact]
    public async Task Image_IsServedToOwner_WithSafeHeaders()
    {
        var fileId = await UploadImageAsync(A);

        using var response = await A.GetAsync($"/api/v1/files/{fileId}");

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("image/png");
        response.Headers.GetValues("X-Content-Type-Options").ShouldContain("nosniff");
        response.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("inline");
        response.Headers.CacheControl!.Private.ShouldBeTrue();
    }

    [Fact]
    public async Task ImageUpload_RequiresTheRightsConfirmation()
    {
        using var bitmap = new SKBitmap(4, 4);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(data.ToArray());
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(file, "file", "unconfirmed.png");

        using var response = await A.PostContentAsync("/api/v1/files/question-images", content);

        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest, text);
        text.ShouldContain("RIGHTS_CONFIRMATION_REQUIRED");
    }

    [Fact]
    public async Task QuestionWithImage_NeedsAltTextOfFiveTo250Characters()
    {
        var (_, testId, _) = await CreateContentAsync("PET-ALT");
        var fileId = await UploadImageAsync(A);
        object WithImage(string? alt) => new
        {
            type = "TrueFalse",
            text = "The diagram shows a pump.",
            points = 1,
            answerKey = new { type = "trueFalse", value = true },
            imageFileId = fileId,
            imageAltText = alt,
        };

        foreach (var alt in new[] { null, "Pump", "[Describe this image]" })
        {
            using var rejected = await A.PostAsync($"/api/v1/tests/{testId}/questions", WithImage(alt));
            var text = await rejected.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
            rejected.StatusCode.ShouldBe(HttpStatusCode.BadRequest, text);
            text.ShouldContain("IMAGE_ALT_TEXT_REQUIRED");
        }

        using var accepted = await A.PostAsync($"/api/v1/tests/{testId}/questions", WithImage("Centrifugal pump cross-section"));
        accepted.StatusCode.ShouldBe(HttpStatusCode.Created, await DescribeAsync(accepted));
    }

    [Fact]
    public async Task PublishingAnInvalidTest_ListsEveryProblem()
    {
        var (_, testId, _) = await CreateContentAsync("PET-PUB");
        (await A.PostAsync($"/api/v1/tests/{testId}/questions/bulk", new { questions = new[] { TrueFalse("Second") } })).Dispose();

        // Make the window lie in the past so publishing has two independent problems.
        using var get = await A.GetAsync($"/api/v1/tests/{testId}");
        var rowVersion = (await ApiClient.JsonAsync(get)).GetProperty("rowVersion").GetString();
        var past = NewTest("Past", rowVersion) with
        {
            AvailableFrom = DateTimeOffset.UtcNow.AddDays(-3),
            AvailableUntil = DateTimeOffset.UtcNow.AddDays(-1),
            QuestionsPerAttempt = 5,
        };
        using (var update = await A.SendAsync(Put($"/api/v1/tests/{testId}", past)))
        {
            update.StatusCode.ShouldBe(HttpStatusCode.OK, await DescribeAsync(update));
        }

        using var publish = await A.PostAsync($"/api/v1/tests/{testId}/publish");

        publish.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        var problem = await ApiClient.JsonAsync(publish);
        problem.GetProperty("code").GetString().ShouldBe("TEST_NOT_PUBLISHABLE");
        var fields = problem.GetProperty("errors").EnumerateArray().Select(e => e.GetProperty("field").GetString()).ToList();
        fields.ShouldContain("availableUntil");
        fields.ShouldContain("questionsPerAttempt");
    }

    [Fact]
    public async Task ValidTest_Publishes_AndQuestionsFreeze()
    {
        var (_, testId, questionId) = await CreateContentAsync("PET-OK");

        using (var publish = await A.PostAsync($"/api/v1/tests/{testId}/publish"))
        {
            publish.StatusCode.ShouldBe(HttpStatusCode.OK, await DescribeAsync(publish));
            (await ApiClient.JsonAsync(publish)).GetProperty("status").GetString().ShouldBe("Published");
        }

        using var edit = await A.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/tests/{testId}/questions/{questionId}"));
        edit.StatusCode.ShouldBe(HttpStatusCode.Conflict);
    }

    [Fact]
    public async Task Today_ListsOpenPublishedTests_AndProgressCountsPerTest()
    {
        var (moduleId, testId, _) = await CreateContentAsync("PET-TDY");
        using (var publish = await A.PostAsync($"/api/v1/tests/{testId}/publish"))
        {
            publish.StatusCode.ShouldBe(HttpStatusCode.OK, await DescribeAsync(publish));
        }

        using var today = await A.GetAsync("/api/v1/tests/today");
        today.StatusCode.ShouldBe(HttpStatusCode.OK, await DescribeAsync(today));
        var row = (await ApiClient.JsonAsync(today)).EnumerateArray().Single(r => string.Equals(r.GetProperty("testId").GetString(), testId, StringComparison.Ordinal));
        row.GetProperty("isOpen").GetBoolean().ShouldBeTrue();
        row.GetProperty("moduleName").GetString().ShouldBe("Drilling PET-TDY");

        using var foreign = await fixture.TeacherB.GetAsync("/api/v1/tests/today");
        (await ApiClient.JsonAsync(foreign)).EnumerateArray().ShouldNotContain(r => string.Equals(r.GetProperty("testId").GetString(), testId, StringComparison.Ordinal));

        using var progress = await A.GetAsync($"/api/v1/modules/{moduleId}/tests/progress");
        progress.StatusCode.ShouldBe(HttpStatusCode.OK, await DescribeAsync(progress));
        var item = (await ApiClient.JsonAsync(progress)).EnumerateArray().Single();
        item.GetProperty("testId").GetString().ShouldBe(testId);
        item.GetProperty("submitted").GetInt32().ShouldBe(0);
        item.GetProperty("flagged").GetInt32().ShouldBe(0);

        using var foreignProgress = await fixture.TeacherB.GetAsync($"/api/v1/modules/{moduleId}/tests/progress");
        foreignProgress.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task SyncGroup_DryRun_ReportsTheDiffWithoutSaving()
    {
        using var admin = await fixture.CreateAdminSessionAsync("content.admin");
        using var group = await admin.PostAsync("/api/v1/admin/groups", new { name = "ДР-25-1", admissionYear = 2025 });
        group.StatusCode.ShouldBe(HttpStatusCode.Created, await DescribeAsync(group));
        var groupId = (await ApiClient.JsonAsync(group)).GetProperty("id").GetString()!;
        using (var members = await admin.PostAsync($"/api/v1/admin/groups/{groupId}/members", new { studentIds = new[] { fixture.Student.Id } }))
        {
            members.StatusCode.ShouldBe(HttpStatusCode.OK, await DescribeAsync(members));
        }

        var (moduleId, _, _) = await CreateContentAsync("PET-SYN");
        using var preview = await A.PostAsync($"/api/v1/modules/{moduleId}/students/sync-group", new { groupId, removeDeparted = true, dryRun = true });
        preview.StatusCode.ShouldBe(HttpStatusCode.OK, await DescribeAsync(preview));
        var diff = await ApiClient.JsonAsync(preview);
        diff.GetProperty("added").GetArrayLength().ShouldBe(1);
        diff.GetProperty("removed").GetArrayLength().ShouldBe(0);

        using var students = await A.GetAsync($"/api/v1/modules/{moduleId}/students");
        (await ApiClient.JsonAsync(students)).GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task StaleRowVersion_IsAConflict()
    {
        var (moduleId, _, _) = await CreateContentAsync("PET-ROW");
        using var get = await A.GetAsync($"/api/v1/modules/{moduleId}");
        var rowVersion = (await ApiClient.JsonAsync(get)).GetProperty("rowVersion").GetString();

        using (var first = await A.SendAsync(Put($"/api/v1/modules/{moduleId}", new { subjectName = "Drilling 1", code = "PET-ROW", rowVersion })))
        {
            first.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using var second = await A.SendAsync(Put($"/api/v1/modules/{moduleId}", new { subjectName = "Drilling 2", code = "PET-ROW", rowVersion }));
        second.StatusCode.ShouldBe(HttpStatusCode.Conflict);
        (await ApiClient.JsonAsync(second)).GetProperty("code").GetString().ShouldBe("CONCURRENCY_CONFLICT");
    }

    [Fact]
    public async Task ModuleCode_IsUniquePerTeacher()
    {
        await CreateContentAsync("PET-DUP");

        using var duplicate = await A.PostAsync("/api/v1/modules", new { subjectName = "Again", code = "PET-DUP" });
        duplicate.StatusCode.ShouldBe(HttpStatusCode.Conflict);

        using var otherTeacher = await fixture.TeacherB.PostAsync("/api/v1/modules", new { subjectName = "Same code", code = "PET-DUP" });
        otherTeacher.StatusCode.ShouldBe(HttpStatusCode.Created);
    }

    [Fact]
    public async Task AccessList_AcceptsOnlyActiveStudents()
    {
        var (moduleId, _, _) = await CreateContentAsync("PET-ACL");

        using (var bad = await A.PostAsync($"/api/v1/modules/{moduleId}/students", new { studentIds = new[] { Guid.NewGuid() } }))
        {
            bad.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        }

        using (var ok = await A.PostAsync($"/api/v1/modules/{moduleId}/students", new { studentIds = new[] { fixture.Student.Id } }))
        {
            ok.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(ok)).GetProperty("added").GetInt32().ShouldBe(1);
        }

        using var list = await A.GetAsync($"/api/v1/modules/{moduleId}/students");
        (await ApiClient.JsonAsync(list)).GetProperty("totalCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task Duplicate_CopiesQuestionsAsDraft()
    {
        var (_, testId, _) = await CreateContentAsync("PET-CPY");

        using var copy = await A.PostAsync($"/api/v1/tests/{testId}/duplicate", new { });

        copy.StatusCode.ShouldBe(HttpStatusCode.Created);
        var body = await ApiClient.JsonAsync(copy);
        body.GetProperty("status").GetString().ShouldBe("Draft");
        body.GetProperty("questionCount").GetInt32().ShouldBe(1);
        body.GetProperty("title").GetString()!.ShouldEndWith("(copy)");
    }

    [Fact]
    public async Task StudentsCannotUseTeacherEndpoints()
    {
        using var student = await fixture.LoginAsync("content.student");
        using var response = await student.GetAsync("/api/v1/modules");
        response.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    private async Task<(string ModuleId, string TestId, string QuestionId)> CreateContentAsync(string code)
    {
        using var module = await A.PostAsync("/api/v1/modules", new { subjectName = "Drilling " + code, code });
        module.StatusCode.ShouldBe(HttpStatusCode.Created, await DescribeAsync(module));
        var moduleId = (await ApiClient.JsonAsync(module)).GetProperty("id").GetString()!;

        using var test = await A.PostAsync($"/api/v1/modules/{moduleId}/tests", NewTest("Midterm"));
        test.StatusCode.ShouldBe(HttpStatusCode.Created, await DescribeAsync(test));
        var testId = (await ApiClient.JsonAsync(test)).GetProperty("id").GetString()!;

        using var question = await A.PostAsync($"/api/v1/tests/{testId}/questions", TrueFalse("Oil is lighter than water."));
        question.StatusCode.ShouldBe(HttpStatusCode.Created, await DescribeAsync(question));
        var questionId = (await ApiClient.JsonAsync(question)).GetProperty("id").GetString()!;
        return (moduleId, testId, questionId);
    }

    private static TestBody NewTest(string title, string? rowVersion = null) =>
        new(title, DateTimeOffset.UtcNow.AddHours(-1), DateTimeOffset.UtcNow.AddDays(7), RowVersion: rowVersion);

    private static object TrueFalse(string text, string? rowVersion = null) => new
    {
        type = "TrueFalse",
        text,
        points = 1,
        answerKey = new { type = "trueFalse", value = true },
        rowVersion,
    };

    private static HttpRequestMessage Put(string url, object body) =>
        new(HttpMethod.Put, url) { Content = System.Net.Http.Json.JsonContent.Create(body) };

    private static async Task<string> UploadImageAsync(ApiClient client)
    {
        using var bitmap = new SKBitmap(20, 10);
        bitmap.Erase(SKColors.OrangeRed);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(SKEncodedImageFormat.Png, 100);
        using var response = await UploadAsync(client, data.ToArray(), "diagram.png");
        response.StatusCode.ShouldBe(HttpStatusCode.Created, await DescribeAsync(response));
        return (await ApiClient.JsonAsync(response)).GetProperty("id").GetString()!;
    }

    private static Task<HttpResponseMessage> UploadAsync(ApiClient client, byte[] bytes, string fileName)
    {
        var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(bytes);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        content.Add(file, "file", fileName);
        content.Add(new StringContent("true"), "rightsConfirmed");
        return client.PostContentAsync("/api/v1/files/question-images", content);
    }

    private static async Task<string> DescribeAsync(HttpResponseMessage response) =>
        $"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri}: "
        + await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);

    /// <summary>Request body for test settings (only the fields the tests vary).</summary>
    private sealed record TestBody(
        string Title,
        DateTimeOffset AvailableFrom,
        DateTimeOffset AvailableUntil,
        int? QuestionsPerAttempt = null,
        string? RowVersion = null);
}
