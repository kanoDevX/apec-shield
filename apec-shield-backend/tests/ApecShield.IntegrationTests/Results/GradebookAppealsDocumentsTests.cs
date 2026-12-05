using System.Net;
using System.Security.Cryptography;
using ApecShield.Domain.Academic;
using ApecShield.Domain.Appeals;
using ApecShield.Domain.Tests;
using ApecShield.IntegrationTests.Exam;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Results;

/// <summary>
/// Acceptance criteria of backend prompt 13: co-teacher roles (F15), the gradebook and its publication (F11), official
/// PDFs with QR verification (F12), appeals (F13) and semesters (F14).
/// </summary>
public sealed class GradebookAppealsDocumentsTests(ExamApiFixture fixture) : IClassFixture<ExamApiFixture>
{
    private const string PermissionDenied = "MODULE_PERMISSION_DENIED";
    private static int _counter;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task CollaboratorRoles_AreEnforced()
    {
        var exam = await SubmittedAttemptAsync();
        var owner = await fixture.TeacherAsync();
        var editor = await CollaboratorAsync(owner, exam.ModuleId, "Editor");
        var grader = await CollaboratorAsync(owner, exam.ModuleId, "Grader");
        var viewer = await CollaboratorAsync(owner, exam.ModuleId, "Viewer");

        // Grader cannot edit questions; Viewer cannot grade; Editor cannot delete the module or manage collaborators.
        await ShouldBeDeniedAsync(await grader.PutAsync($"/api/v1/tests/{exam.TestId}/questions/{exam.QuestionId}", new { }));
        await ShouldBeDeniedAsync(await viewer.PostAsync($"/api/v1/attempts/{exam.AttemptId}/grade",
            new { items = new[] { new { questionId = exam.QuestionId, points = 1 } } }));
        await ShouldBeDeniedAsync(await editor.SendAsync(new HttpRequestMessage(HttpMethod.Delete, $"/api/v1/modules/{exam.ModuleId}")));
        await ShouldBeDeniedAsync(await editor.PostAsync($"/api/v1/modules/{exam.ModuleId}/collaborators",
            new { teacherId = Guid.NewGuid(), role = "Viewer" }));

        // What each role may do.
        using (var module = await editor.GetAsync($"/api/v1/modules/{exam.ModuleId}"))
        {
            module.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(module)).GetProperty("myRole").GetString().ShouldBe("Editor");
        }

        using (var results = await viewer.GetAsync($"/api/v1/tests/{exam.TestId}/attempts"))
        {
            results.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        using (var grade = await grader.PostAsync($"/api/v1/attempts/{exam.AttemptId}/grade",
                   new { items = new[] { new { questionId = exam.QuestionId, points = 1 } } }))
        {
            grade.StatusCode.ShouldNotBe(HttpStatusCode.Forbidden, await grade.Content.ReadAsStringAsync(Ct));
            grade.StatusCode.ShouldNotBe(HttpStatusCode.NotFound);
        }

        // A teacher without a role still sees nothing: 404, never 403.
        using var stranger = await (await fixture.OtherTeacherAsync()).GetAsync($"/api/v1/modules/{exam.ModuleId}/gradebook");
        stranger.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task Gradebook_WeightsAdjustmentsAndPublication()
    {
        var exam = await SubmittedAttemptAsync();
        var owner = await fixture.TeacherAsync();
        using (var items = await owner.PutAsync($"/api/v1/modules/{exam.ModuleId}/gradebook/items",
                   new { items = new[] { new { testId = exam.TestId, weight = 100 } } }))
        {
            items.StatusCode.ShouldBe(HttpStatusCode.OK, await items.Content.ReadAsStringAsync(Ct));
            (await ApiClient.JsonAsync(items)).GetProperty("isFinal").GetBoolean().ShouldBeTrue();
        }

        (await StudentItemsAsync(exam.Student)).ShouldBe(0, "grades are hidden until published");

        using (var adjust = await owner.PutAsync($"/api/v1/modules/{exam.ModuleId}/gradebook/{exam.StudentId}",
                   new { adjustedPercent = 95, comment = "Oral defence of the project" }))
        {
            adjust.StatusCode.ShouldBe(HttpStatusCode.OK, await adjust.Content.ReadAsStringAsync(Ct));
            var final = (await ApiClient.JsonAsync(adjust)).GetProperty("final");
            final.GetProperty("letter").GetString().ShouldBe("A");
            final.GetProperty("traditional").GetInt32().ShouldBe(5);
        }

        using (var publish = await owner.PostAsync($"/api/v1/modules/{exam.ModuleId}/gradebook/items/{exam.TestId}/publish"))
        {
            publish.StatusCode.ShouldBe(HttpStatusCode.OK, await publish.Content.ReadAsStringAsync(Ct));
            (await ApiClient.JsonAsync(publish)).GetProperty("notifiedStudents").GetInt32().ShouldBe(1);
        }

        (await StudentItemsAsync(exam.Student)).ShouldBe(1);
        await fixture.DispatchOutboxAsync();
        (await ExamApiFixture.NotificationTypesAsync(exam.Student)).ShouldContain("GradesPublished");

        using var export = await owner.GetAsync($"/api/v1/modules/{exam.ModuleId}/gradebook/export?lang=kk");
        export.StatusCode.ShouldBe(HttpStatusCode.OK);
        export.Content.Headers.ContentType!.MediaType.ShouldBe("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
    }

    [Fact]
    public async Task AcceptedAppeal_RegradesAndNotifies()
    {
        var exam = await SubmittedAttemptAsync();
        using var created = await exam.Student.PostAsync($"/api/v1/me/attempts/{exam.AttemptId}/appeals",
            new { questionId = exam.QuestionId, text = "My answer matches the textbook definition of porosity." });
        created.StatusCode.ShouldBe(HttpStatusCode.OK, await created.Content.ReadAsStringAsync(Ct));
        var appealId = (await ApiClient.JsonAsync(created)).GetProperty("id").GetGuid();
        var before = (await fixture.AttemptAsync(exam.AttemptId)).Score ?? 0m;

        using var resolved = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/appeals/{appealId}/resolve",
            new { decision = "Accept", reply = "Agreed, the wording was ambiguous.", regrade = new { points = 1 } });

        resolved.StatusCode.ShouldBe(HttpStatusCode.OK, await resolved.Content.ReadAsStringAsync(Ct));
        (await fixture.AttemptAsync(exam.AttemptId)).Score.ShouldBe(before + 1);
        await using var db = fixture.Database.AsSystem();
        (await db.Appeals.SingleAsync(a => a.Id == appealId, Ct)).Status.ShouldBe(AppealStatus.Accepted);
        await fixture.DispatchOutboxAsync();
        (await ExamApiFixture.NotificationTypesAsync(exam.Student)).ShouldContain("AppealResolved");
    }

    [Fact]
    public async Task AcceptForAll_GivesFullCreditToEveryAttempt_AndAcceptsOpenAppeals()
    {
        var (first, firstClient) = await fixture.NewStudentAsync();
        var (second, secondClient) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([first.Id, second.Id],
            configure: s => s with { Kind = TestKind.Quiz, ResultVisibility = ResultVisibility.ScoreAndReview });
        var attempts = new List<Guid>();
        foreach (var client in new[] { firstClient, secondClient })
        {
            var attemptId = await ExamApiFixture.StartAsync(client, testId);
            using var submit = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit");
            submit.StatusCode.ShouldBe(HttpStatusCode.OK);
            attempts.Add(attemptId);
        }

        await using var db = fixture.Database.AsSystem();
        var questionId = await db.Questions.Where(q => q.TestId == testId).OrderBy(q => q.OrderIndex).Select(q => q.Id).FirstAsync(Ct);
        using (var appeal = await firstClient.PostAsync($"/api/v1/me/attempts/{attempts[0]}/appeals",
                   new { questionId, text = "Two of the options mean the same thing in Kazakh." }))
        {
            appeal.StatusCode.ShouldBe(HttpStatusCode.OK, await appeal.Content.ReadAsStringAsync(Ct));
        }

        using var accepted = await (await fixture.TeacherAsync()).PostAsync($"/api/v1/tests/{testId}/appeals/accept-for-all",
            new { questionId, reply = "The question was ambiguous; full credit for everyone." });

        accepted.StatusCode.ShouldBe(HttpStatusCode.OK, await accepted.Content.ReadAsStringAsync(Ct));
        var json = await ApiClient.JsonAsync(accepted);
        json.GetProperty("attempts").GetInt32().ShouldBe(2);
        json.GetProperty("appealsResolved").GetInt32().ShouldBe(1);
        foreach (var attemptId in attempts)
        {
            (await fixture.AttemptAsync(attemptId)).Score.ShouldBe(1m);
        }

        (await db.Appeals.AsNoTracking().SingleAsync(a => a.AttemptId == attempts[0], Ct)).Status.ShouldBe(AppealStatus.Accepted);
    }

    [Fact]
    public async Task AppealAfterTheWindow_IsRefused()
    {
        var exam = await SubmittedAttemptAsync();
        fixture.Time.Advance(TimeSpan.FromDays(4) + TimeSpan.FromHours(1)); // test window ends after 1 day, appeals 3 days later
        var student = await fixture.LoginAsync(exam.StudentUserName); // the earlier session has expired by now

        using var late = await student.PostAsync($"/api/v1/me/attempts/{exam.AttemptId}/appeals",
            new { questionId = exam.QuestionId, text = "My answer matches the textbook definition of porosity." });

        (await ApiClient.JsonAsync(late)).GetProperty("code").GetString().ShouldBe(AppealWindow.ClosedCode);
    }

    [Fact]
    public async Task Documents_AreStoredHashedAndVerifiable()
    {
        var exam = await SubmittedAttemptAsync();
        var owner = await fixture.TeacherAsync();

        using var sheet = await owner.PostAsync($"/api/v1/tests/{exam.TestId}/documents/exam-record?lang=kk");
        sheet.StatusCode.ShouldBe(HttpStatusCode.OK, await sheet.Content.ReadAsStringAsync(Ct));
        sheet.Content.Headers.ContentType!.MediaType.ShouldBe("application/pdf");
        var bytes = await sheet.Content.ReadAsByteArrayAsync(Ct);
        System.Text.Encoding.ASCII.GetString(bytes, 0, 5).ShouldBe("%PDF-");

        await using var db = fixture.Database.AsSystem();
        var document = await db.IssuedDocuments.AsNoTracking().Where(d => d.TestId == exam.TestId)
            .OrderByDescending(d => d.IssuedAt).FirstAsync(Ct);
        document.Sha256.ShouldBe(Convert.ToHexStringLower(SHA256.HashData(bytes)));
        document.Language.ShouldBe("kk");

        var anonymous = await fixture.NewClientAsync();
        using (var verify = await anonymous.GetAsync($"/api/v1/documents/verify/{document.Id}"))
        {
            verify.StatusCode.ShouldBe(HttpStatusCode.OK);
            var json = await ApiClient.JsonAsync(verify);
            json.GetProperty("valid").GetBoolean().ShouldBeTrue();
            json.GetProperty("kind").GetString().ShouldBe("ExamRecordSheet");
            json.TryGetProperty("number", out _).ShouldBeFalse("no details beyond type and date");
        }

        using (var forged = await anonymous.GetAsync($"/api/v1/documents/verify/{Guid.NewGuid()}"))
        {
            (await ApiClient.JsonAsync(forged)).GetProperty("valid").GetBoolean().ShouldBeFalse();
        }

        using (var again = await owner.GetAsync($"/api/v1/documents/{document.Id}"))
        {
            (await again.Content.ReadAsByteArrayAsync(Ct)).ShouldBe(bytes);
        }

        foreach (var url in new[]
                 {
                     $"/api/v1/modules/{exam.ModuleId}/documents/student-result/{exam.StudentId}?lang=ru",
                     $"/api/v1/attempts/{exam.AttemptId}/documents/incident-report?lang=en",
                 })
        {
            using var pdf = await owner.PostAsync(url);
            pdf.StatusCode.ShouldBe(HttpStatusCode.OK, await pdf.Content.ReadAsStringAsync(Ct));
        }

        using var stranger = await (await fixture.OtherTeacherAsync()).GetAsync($"/api/v1/documents/{document.Id}");
        stranger.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task ArchivingASemester_ArchivesItsModules_AndBlocksNewOnes()
    {
        var admin = await fixture.AdminAsync();
        var n = Interlocked.Increment(ref _counter);
        using var created = await admin.PostAsync("/api/v1/admin/semesters", new
        {
            academicYearId = AcademicDefaults.AcademicYearId,
            term = "Spring",
            name = $"Spring 2027 #{n}",
            startsOn = "2027-02-01",
            endsOn = "2027-06-30",
        });
        created.StatusCode.ShouldBe(HttpStatusCode.OK, await created.Content.ReadAsStringAsync(Ct));
        var semesterId = (await ApiClient.JsonAsync(created)).GetProperty("id").GetGuid();

        var owner = await fixture.TeacherAsync();
        using (var module = await owner.PostAsync("/api/v1/modules", new { subjectName = "Petrophysics", code = $"PP-{n}", semesterId }))
        {
            module.StatusCode.ShouldBe(HttpStatusCode.Created, await module.Content.ReadAsStringAsync(Ct));
        }

        using (var archived = await admin.PostAsync($"/api/v1/admin/semesters/{semesterId}/archive"))
        {
            archived.StatusCode.ShouldBe(HttpStatusCode.OK, await archived.Content.ReadAsStringAsync(Ct));
            (await ApiClient.JsonAsync(archived)).GetProperty("archivedModules").GetInt32().ShouldBe(1);
        }

        using var refused = await owner.PostAsync("/api/v1/modules", new { subjectName = "Petrophysics", code = $"PQ-{n}", semesterId });
        (await ApiClient.JsonAsync(refused)).GetProperty("code").GetString().ShouldBe(Semester.ArchivedCode);
    }

    private static async Task ShouldBeDeniedAsync(HttpResponseMessage response)
    {
        using (response)
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Forbidden, await response.Content.ReadAsStringAsync(Ct));
            (await ApiClient.JsonAsync(response)).GetProperty("code").GetString().ShouldBe(PermissionDenied);
        }
    }

    private async Task<ApiClient> CollaboratorAsync(ApiClient owner, Guid moduleId, string role)
    {
        var (user, client) = await fixture.CreateTeacherSessionAsync($"be13.{role.ToLowerInvariant()}{Interlocked.Increment(ref _counter)}");
        using var added = await owner.PostAsync($"/api/v1/modules/{moduleId}/collaborators", new { teacherId = user.Id, role });
        added.StatusCode.ShouldBe(HttpStatusCode.OK, await added.Content.ReadAsStringAsync(Ct));
        return client;
    }

    private static async Task<int> StudentItemsAsync(ApiClient student)
    {
        using var mine = await student.GetAsync("/api/v1/me/gradebook");
        mine.StatusCode.ShouldBe(HttpStatusCode.OK);
        return (await ApiClient.JsonAsync(mine)).GetProperty("modules").EnumerateArray()
            .Sum(m => m.GetProperty("items").GetArrayLength());
    }

    /// <summary>
    /// A published quiz (window ends in a day; its review is visible right after submitting, which appeals need) with one
    /// submitted attempt that answered nothing.
    /// </summary>
    private async Task<Exam> SubmittedAttemptAsync()
    {
        var (student, client) = await fixture.NewStudentAsync();
        var testId = await fixture.SeedTestAsync([student.Id],
            configure: s => s with { Kind = TestKind.Quiz, ResultVisibility = ResultVisibility.ScoreAndReview });
        var attemptId = await ExamApiFixture.StartAsync(client, testId);
        using (var submit = await client.PostAsync($"/api/v1/me/attempts/{attemptId}/submit"))
        {
            submit.StatusCode.ShouldBe(HttpStatusCode.OK);
        }

        await using var db = fixture.Database.AsSystem();
        var test = await db.Tests.AsNoTracking().Include(t => t.Questions).SingleAsync(t => t.Id == testId, Ct);
        return new Exam(test.ModuleId, testId, test.Questions.OrderBy(q => q.OrderIndex).First().Id, attemptId, student.Id,
            student.UserName!, client);
    }

    private sealed record Exam(Guid ModuleId, Guid TestId, Guid QuestionId, Guid AttemptId, Guid StudentId, string StudentUserName,
        ApiClient Student);
}
