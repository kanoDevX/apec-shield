using System.Net;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using ApecShield.Domain.Academic;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Content;

/// <summary>Acceptance criteria of backend prompt 10 (question bank, versioning, draw rules, import/export).</summary>
public sealed class QuestionBankApiTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private const string MoodleSample = """
        <?xml version="1.0" encoding="UTF-8"?>
        <quiz>
          <question type="category"><category><text>$course$/top/По умолчанию для ПТ-21/Бурение/Скважины</text></category></question>
          <question type="multichoice">
            <name><text>Схема ПВО</text></name>
            <questiontext format="html">
              <text><![CDATA[<p>Что изображено?</p><p><img src="@@PLUGINFILE@@/%D1%81%D1%85%D0%B5%D0%BC%D0%B0.png" alt="Схема"></p>]]></text>
              <file name="схема.png" path="/" encoding="base64">iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==</file>
            </questiontext>
            <defaultgrade>2</defaultgrade>
            <single>true</single>
            <answer fraction="100" format="html"><text>Превентор</text><feedback><text>Верно</text></feedback></answer>
            <answer fraction="0" format="html"><text>Насос</text></answer>
            <tags><tag><text>ПВО</text></tag></tags>
          </question>
          <question type="truefalse">
            <name><text>Плотность</text></name>
            <questiontext format="moodle_auto_format"><text>Нефть легче воды.</text></questiontext>
            <answer fraction="100"><text>true</text></answer>
            <answer fraction="0"><text>false</text></answer>
          </question>
          <question type="calculatedmulti">
            <name><text>Формула</text></name>
            <questiontext format="html"><text>{a} + {b} = ?</text></questiontext>
          </question>
        </quiz>
        """;

    private static readonly string[] DefaultTags = ["тест"];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task OtherTeacher_Gets404_UntilTheCategoryIsShared()
    {
        var owner = await fixture.TeacherAsync();
        var other = await fixture.OtherTeacherAsync();
        var categoryId = await CreateCategoryAsync(owner, "Общий доступ");
        var questionId = await CreateQuestionAsync(owner, categoryId, "Что такое ПВО?");
        var otherId = await UserIdAsync("exam.other.teacher");

        await ExpectAsync(other.GetAsync($"/api/v1/bank/questions/{questionId}"), HttpStatusCode.NotFound);
        await ExpectAsync(other.GetAsync($"/api/v1/bank/categories/{categoryId}/export?format=Gift"), HttpStatusCode.NotFound);
        await ExpectAsync(other.GetAsync($"/api/v1/bank/categories/{categoryId}/shares"), HttpStatusCode.NotFound);

        await ExpectAsync(owner.PutAsync($"/api/v1/bank/categories/{categoryId}/shares", new { teacherId = otherId, role = "Viewer" }), HttpStatusCode.OK);
        var shared = await ExpectAsync(other.GetAsync($"/api/v1/bank/questions/{questionId}"), HttpStatusCode.OK);
        shared.GetProperty("canEdit").GetBoolean().ShouldBeFalse();
        await ExpectAsync(other.PutAsync($"/api/v1/bank/questions/{questionId}", Update(categoryId, "Правка зрителя", shared)), HttpStatusCode.NotFound);

        await ExpectAsync(owner.PutAsync($"/api/v1/bank/categories/{categoryId}/shares", new { teacherId = otherId, role = "Editor" }), HttpStatusCode.OK);
        var edited = await ExpectAsync(other.PutAsync($"/api/v1/bank/questions/{questionId}", Update(categoryId, "Правка редактора", shared)),
            HttpStatusCode.OK);
        edited.GetProperty("currentVersionNo").GetInt32().ShouldBe(2);

        await ExpectAsync(owner.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/bank/categories/{categoryId}/shares/{otherId}")),
            HttpStatusCode.NoContent, HttpStatusCode.OK);
        await ExpectAsync(other.GetAsync($"/api/v1/bank/questions/{questionId}"), HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task EditingABankQuestion_AfterAnAttempt_ChangesNeitherReviewNorGrade()
    {
        var teacher = await fixture.TeacherAsync();
        var (student, client) = await fixture.NewStudentAsync();
        var categoryId = await CreateCategoryAsync(teacher, "Неизменность");
        var bankId = await CreateQuestionAsync(teacher, categoryId, "Плотность пресной воды?");
        var testId = await SeedDraftTestAsync([student.Id]);
        await ExpectAsync(teacher.PostAsync($"/api/v1/tests/{testId}/questions/from-bank", new { bankQuestionIds = new[] { bankId } }),
            HttpStatusCode.OK, HttpStatusCode.Created);
        await ExpectAsync(teacher.PostAsync($"/api/v1/tests/{testId}/publish"), HttpStatusCode.OK);

        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        var question = await ExamApiFixture.QuestionAsync(client, attemptId, 1);
        var right = question.GetProperty("options").EnumerateArray()
            .Single(o => string.Equals(o.GetProperty("text").GetString(), "1000", StringComparison.Ordinal)).GetProperty("id").GetString();
        await ExpectAsync(client.PutAsync($"/api/v1/me/attempts/{attemptId}/questions/1/answer",
            new { answer = new { type = "singleChoice", optionId = right }, clientSentAt = fixture.Time.GetUtcNow() }), HttpStatusCode.OK);
        await ExpectAsync(client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit"), HttpStatusCode.OK);
        var before = await fixture.AttemptAsync(attemptId);
        before.Score.ShouldBe(1m);

        // The bank question gets version 2 with another text and the other option marked correct.
        var current = await ExpectAsync(teacher.GetAsync($"/api/v1/bank/questions/{bankId}"), HttpStatusCode.OK);
        var v1 = current.GetProperty("current").GetProperty("id").GetGuid();
        await ExpectAsync(teacher.PutAsync($"/api/v1/bank/questions/{bankId}", Update(categoryId, "ИЗМЕНЁННЫЙ ТЕКСТ", current, flipCorrect: true)),
            HttpStatusCode.OK);
        await ExpectAsync(teacher.PostAsync($"/api/v1/tests/{testId}/regrade"), HttpStatusCode.OK);

        var after = await fixture.AttemptAsync(attemptId);
        after.Score.ShouldBe(1m);
        after.Questions.Single().QuestionVersionId.ShouldBe(v1);
        using var review = await teacher.GetAsync($"/api/v1/attempts/{attemptId}");
        var body = await review.Content.ReadAsStringAsync(Ct);
        review.StatusCode.ShouldBe(HttpStatusCode.OK, body);
        body.ShouldContain("Плотность пресной воды?");
        body.ShouldNotContain("ИЗМЕНЁННЫЙ ТЕКСТ");
    }

    [Fact]
    public async Task DrawRule_GivesThirtyStudentsDifferentSetsWithoutDuplicates()
    {
        var teacher = await fixture.TeacherAsync();
        var (categoryId, pool) = await SeedBankAsync("Бурение (40)", 40);
        var students = new List<(Guid Id, ApiClient Client)>();
        for (var i = 0; i < 30; i++)
        {
            var (user, client) = await fixture.NewStudentAsync();
            students.Add((user.Id, client));
        }

        var testId = await SeedDraftTestAsync(students.Select(s => s.Id));
        await ExpectAsync(teacher.PostAsync($"/api/v1/tests/{testId}/draw-rules", new { categoryId, count = 10 }), HttpStatusCode.OK, HttpStatusCode.Created);
        await ExpectAsync(teacher.PostAsync($"/api/v1/tests/{testId}/publish"), HttpStatusCode.OK);

        var sets = new List<string>();
        foreach (var (_, client) in students)
        {
            var attempt = await fixture.AttemptAsync(await ExamApiFixture.StartAsync(client, testId));
            var questionIds = attempt.Questions.Select(q => q.QuestionId).ToList();
            await using var db = fixture.Database.AsSystem();
            var bankIds = await db.Questions.Where(q => questionIds.Contains(q.Id)).Select(q => q.BankQuestionId!.Value).ToListAsync(Ct);

            bankIds.Count.ShouldBe(10);
            bankIds.Distinct().Count().ShouldBe(10, "no question twice in one attempt");
            bankIds.ShouldAllBe(id => pool.Contains(id));
            attempt.Questions.ShouldAllBe(q => q.QuestionVersionId != null);
            sets.Add(string.Join(',', bankIds.Order()));
        }

        sets.Distinct(StringComparer.Ordinal).Count().ShouldBe(30, "C(40,10) ≈ 8.5·10⁸ sets: 30 students get 30 different sets");
    }

    [Fact]
    public async Task Publish_WithAPoolThatBecameTooSmall_FailsWithTheNumbers()
    {
        var teacher = await fixture.TeacherAsync();
        var (categoryId, pool) = await SeedBankAsync("Маленький пул", 6);
        var testId = await SeedDraftTestAsync([]);
        var rule = await ExpectAsync(teacher.PostAsync($"/api/v1/tests/{testId}/draw-rules", new { categoryId, count = 5 }),
            HttpStatusCode.OK, HttpStatusCode.Created);
        rule.GetProperty("warning").GetString().ShouldBe("DRAW_POOL_SMALL");
        await ExpectAsync(teacher.PostAsync("/api/v1/bank/questions/bulk", new { questionIds = pool.Take(3), action = "Archive" }), HttpStatusCode.OK);

        using var publish = await teacher.PostAsync($"/api/v1/tests/{testId}/publish");
        var problem = await ApiClient.JsonAsync(publish);

        publish.IsSuccessStatusCode.ShouldBeFalse();
        problem.GetProperty("code").GetString().ShouldBe("DRAW_POOL_TOO_SMALL");
        var detail = problem.GetProperty("detail").GetString()!;
        detail.ShouldContain("3");
        detail.ShouldContain("5");
    }

    [Fact]
    public async Task MoodleImport_PreviewThenImport_ThenExport()
    {
        var teacher = await fixture.TeacherAsync();
        var categoryId = await CreateCategoryAsync(teacher, "Импорт Moodle");

        var preview = await ExpectAsync(teacher.PostContentAsync("/api/v1/bank/import/preview?format=MoodleXml", File(MoodleSample, "bank.xml")),
            HttpStatusCode.OK);
        preview.GetProperty("total").GetInt32().ShouldBe(3);
        preview.GetProperty("ok").GetInt32().ShouldBe(1);
        preview.GetProperty("convertedWithLoss").GetInt32().ShouldBe(1);
        preview.GetProperty("unsupported").GetInt32().ShouldBe(1);
        var items = preview.GetProperty("items").EnumerateArray().ToList();
        items[0].GetProperty("notes").EnumerateArray().Select(n => n.GetString()).ShouldContain("FEEDBACK_DROPPED");
        items[0].GetProperty("categoryPath").GetString().ShouldBe("Бурение/Скважины");
        items[2].GetProperty("notes")[0].GetString().ShouldBe("CALCULATED_MULTI_NOT_SUPPORTED");

        var imported = await ExpectAsync(teacher.PostContentAsync(
            $"/api/v1/bank/import?format=MoodleXml&categoryId={categoryId}&createSubcategories=true", File(MoodleSample, "bank.xml")), HttpStatusCode.OK);
        imported.GetProperty("imported").GetInt32().ShouldBe(2);
        imported.GetProperty("skipped").GetInt32().ShouldBe(1);
        imported.GetProperty("categoriesCreated").GetInt32().ShouldBe(2);
        var first = await ExpectAsync(teacher.GetAsync($"/api/v1/bank/questions/{imported.GetProperty("questionIds")[0].GetGuid()}"), HttpStatusCode.OK);
        first.GetProperty("current").GetProperty("imageFileId").ValueKind.ShouldBe(JsonValueKind.String);
        first.GetProperty("current").GetProperty("source").GetString().ShouldBe("FileImport");
        first.GetProperty("tags").EnumerateArray().Select(t => t.GetString()).ShouldBe(["пво"]);

        using var export = await teacher.GetAsync($"/api/v1/bank/categories/{categoryId}/export?format=Gift");
        var gift = await export.Content.ReadAsStringAsync(Ct);
        export.StatusCode.ShouldBe(HttpStatusCode.OK, gift);
        gift.ShouldContain("$CATEGORY: $course$/top/Бурение/Скважины");
        gift.ShouldContain("Нефть легче воды.");
    }

    [Fact]
    public async Task Import_RejectsXxe_AndAikenCannotBeExported()
    {
        var teacher = await fixture.TeacherAsync();
        var categoryId = await CreateCategoryAsync(teacher, "Безопасность");
        const string xxe = """
            <?xml version="1.0"?>
            <!DOCTYPE quiz [ <!ENTITY xxe SYSTEM "file:///etc/passwd"> ]>
            <quiz><question type="essay"><questiontext><text>&xxe;</text></questiontext></question></quiz>
            """;

        using var preview = await teacher.PostContentAsync("/api/v1/bank/import/preview?format=MoodleXml", File(xxe, "xxe.xml"));
        preview.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ApiClient.JsonAsync(preview)).GetProperty("code").GetString().ShouldBe("IMPORT_XML_DTD_FORBIDDEN");

        using var export = await teacher.GetAsync($"/api/v1/bank/categories/{categoryId}/export?format=Aiken");
        export.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await ApiClient.JsonAsync(export)).GetProperty("code").GetString().ShouldBe("EXPORT_FORMAT_NOT_SUPPORTED");
    }

    private static MultipartFormDataContent File(string text, string name)
    {
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(text));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/xml");
        return new MultipartFormDataContent { { file, "file", name } };
    }

    private static object Question(string text, bool flipCorrect = false) => new
    {
        type = "SingleChoice",
        text,
        points = 1,
        options = new[] { new { text = "1000", isCorrect = !flipCorrect }, new { text = "500", isCorrect = flipCorrect } },
    };

    private static object Update(Guid categoryId, string text, JsonElement current, bool flipCorrect = false) => new
    {
        categoryId,
        question = Question(text, flipCorrect),
        rowVersion = current.GetProperty("rowVersion").GetString(),
    };

    private static async Task<Guid> CreateCategoryAsync(ApiClient teacher, string name)
    {
        var category = await ExpectAsync(teacher.PostAsync("/api/v1/bank/categories", new { name = $"{name} {Guid.NewGuid().ToString("N")[..8]}" }),
            HttpStatusCode.Created);
        return category.GetProperty("id").GetGuid();
    }

    private static async Task<Guid> CreateQuestionAsync(ApiClient teacher, Guid categoryId, string text)
    {
        var question = await ExpectAsync(teacher.PostAsync("/api/v1/bank/questions", new { categoryId, question = Question(text), tags = DefaultTags }),
            HttpStatusCode.OK, HttpStatusCode.Created);
        return question.GetProperty("id").GetGuid();
    }

    private static async Task<JsonElement> ExpectAsync(Task<HttpResponseMessage> call, params HttpStatusCode[] expected)
    {
        using var response = await call;
        var body = await response.Content.ReadAsStringAsync(Ct);
        expected.ShouldContain(response.StatusCode, body);
        return body.Length == 0 ? default : JsonDocument.Parse(body).RootElement.Clone();
    }

    private async Task<Guid> UserIdAsync(string userName)
    {
        await using var db = fixture.Database.AsSystem();
        return await db.Users.Where(u => u.UserName == userName).Select(u => u.Id).SingleAsync(Ct);
    }

    /// <summary>A category of the fixture teacher with <paramref name="count"/> single-choice questions (mixed difficulty).</summary>
    private async Task<(Guid CategoryId, HashSet<Guid> Questions)> SeedBankAsync(string name, int count)
    {
        var now = fixture.Time.GetUtcNow();
        await using var db = fixture.Database.AsSystem();
        var category = QuestionBankCategory.Create(fixture.Teacher.Id, $"{name} {Guid.NewGuid():N}", null);
        db.QuestionBankCategories.Add(category);
        var ids = new HashSet<Guid>();
        for (var i = 0; i < count; i++)
        {
            var content = new QuestionContent(QuestionType.SingleChoice, $"Вопрос {i + 1}", 1, (Difficulty)(i % 3),
                [new OptionDraft("Да", true), new OptionDraft("Нет", false)], new ChoiceKey());
            var (question, version) = BankQuestion.Create(category, content, $"вопрос {i + 1}", null, fixture.Teacher.Id, now);
            db.BankQuestions.Add(question);
            db.BankQuestionVersions.Add(version);
            ids.Add(question.Id);
        }

        await db.SaveChangesAsync(Ct);
        return (category.Id, ids);
    }

    /// <summary>A draft test of the fixture teacher, open now, with the students assigned to its module.</summary>
    private async Task<Guid> SeedDraftTestAsync(IEnumerable<Guid> students)
    {
        var now = fixture.Time.GetUtcNow();
        await using var db = fixture.Database.AsSystem();
        var module = Module.Create(fixture.Teacher.Id, "Банк вопросов", $"BK-{Guid.NewGuid():N}"[..12], null, AcademicDefaults.SemesterId);
        db.Modules.Add(module);
        foreach (var student in students)
        {
            module.AssignStudent(student, fixture.Teacher.Id, now);
        }

        var test = Test.Create(module.Id, new TestSettings("Банк " + Guid.NewGuid().ToString("N")[..6], ContentLanguage.Ru, 30,
            now.AddHours(-1), now.AddDays(1), ShuffleQuestions: false));
        db.Tests.Add(test);
        await db.SaveChangesAsync(Ct);
        return test.Id;
    }
}
