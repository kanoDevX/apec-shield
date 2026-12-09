using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Text;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Infrastructure.Identity;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Auth;

/// <summary>Admin panel API: accounts, the single-Admin guarantee, bulk import and the audit log.</summary>
[Collection(SerialTestGroup.Name)]
public sealed class AdminApiTests(AdminApiFixture fixture) : IClassFixture<AdminApiFixture>
{
    private ApiClient Admin => fixture.Admin;

    [Fact]
    public async Task SecondAdmin_CannotBeCreatedThroughTheApi()
    {
        using var response = await Admin.PostAsync("/api/v1/admin/users", new
        {
            role = Roles.Admin,
            fullName = "Second Admin",
            userName = "admin.two",
            preferredLanguage = "en",
        });

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task SecondAdmin_IsRejectedByTheDatabase()
    {
        var user = await fixture.CreateUserAsync("db.admin.two", Roles.Teacher);

        await using var db = fixture.Database.AsSystem();
        db.UserRoles.Add(new IdentityUserRole<Guid> { UserId = user.Id, RoleId = RoleSeed.AdminId });

        var error = await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(TestContext.Current.CancellationToken));
        error.InnerException!.Message.ShouldContain("UX_UserRoles_SingleAdmin");
    }

    [Fact]
    public async Task CreateTeacher_ReturnsTemporaryPasswordOnce_AndForcesChange()
    {
        using var created = await Admin.PostAsync("/api/v1/admin/users", new
        {
            role = Roles.Teacher,
            fullName = "Айгерім Сәрсенова",
            userName = "sarsenova.aigerim",
            preferredLanguage = "kk",
        });

        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        created.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var body = await ApiClient.JsonAsync(created);
        var temporaryPassword = body.GetProperty("temporaryPassword").GetString()!;
        var id = body.GetProperty("user").GetProperty("id").GetString();

        using (var details = await Admin.GetAsync($"/api/v1/admin/users/{id}"))
        {
            (await details.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldNotContain(temporaryPassword);
        }

        using var teacher = await fixture.NewClientAsync();
        using var login = await teacher.PostAsync("/api/v1/auth/login", new { userName = "sarsenova.aigerim", password = temporaryPassword });
        (await ApiClient.JsonAsync(login)).GetProperty("status").GetString().ShouldBe("PasswordChangeRequired");
    }

    [Fact]
    public async Task UserNameSuggestion_Transliterates()
    {
        using var response = await Admin.GetAsync("/api/v1/admin/users/suggest-username?fullName=" +
            Uri.EscapeDataString("Жұмабаев Ерлан"));

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ApiClient.JsonAsync(response)).GetProperty("userName").GetString().ShouldBe("zhumabaev.erlan");
    }

    [Fact]
    public async Task ResetPassword_RevokesSessions()
    {
        var student = await fixture.CreateUserAsync("reset.student", Roles.Student);
        using var session = await fixture.LoginAsync("reset.student");

        using (var reset = await Admin.PostAsync($"/api/v1/admin/users/{student.Id}/reset-password"))
        {
            reset.StatusCode.ShouldBe(HttpStatusCode.OK);
            (await ApiClient.JsonAsync(reset)).GetProperty("temporaryPassword").GetString().ShouldNotBeNullOrEmpty();
        }

        using var refresh = await session.PostAsync("/api/v1/auth/refresh");
        refresh.StatusCode.ShouldBe(HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task BulkImport_Of200Students_IsFast_AndSlipDownloadsOnce()
    {
        var csv = new StringBuilder("FullName,Group,PreferredLanguage\n");
        for (var i = 0; i < 200; i++)
        {
            csv.Append(System.Globalization.CultureInfo.InvariantCulture, $"Студент Номер{ToLetters(i)},НД-24-{i % 4 + 1},ru\n");
        }

        var stopwatch = Stopwatch.StartNew();
        using var content = new MultipartFormDataContent();
        var file = new ByteArrayContent(Encoding.UTF8.GetBytes(csv.ToString()));
        file.Headers.ContentType = new MediaTypeHeaderValue("text/csv");
        content.Add(file, "file", "students.csv");

        using var preview = await Admin.PostContentAsync("/api/v1/admin/students/import", content);
        preview.StatusCode.ShouldBe(HttpStatusCode.OK);
        var report = await ApiClient.JsonAsync(preview);
        report.GetProperty("validRows").GetInt32().ShouldBe(200);
        var importId = report.GetProperty("importId").GetString();

        using var confirm = await Admin.PostAsync($"/api/v1/admin/students/import/{importId}/confirm?slipLanguage=ru");
        confirm.StatusCode.ShouldBe(HttpStatusCode.OK);
        stopwatch.Stop();
        var result = await ApiClient.JsonAsync(confirm);
        result.GetProperty("created").GetInt32().ShouldBe(200);
        stopwatch.Elapsed.ShouldBeLessThan(TimeSpan.FromSeconds(5));

        var slipUrl = $"/api/v1/admin/students/import/slips/{result.GetProperty("slipToken").GetString()}";
        using (var slip = await Admin.GetAsync(slipUrl))
        {
            slip.StatusCode.ShouldBe(HttpStatusCode.OK);
            slip.Content.Headers.ContentDisposition!.DispositionType.ShouldBe("attachment");
            (await slip.Content.ReadAsStringAsync(TestContext.Current.CancellationToken)).ShouldContain("https://");
        }

        using var second = await Admin.GetAsync(slipUrl);
        second.StatusCode.ShouldBe(HttpStatusCode.NotFound);
    }

    [Fact]
    public async Task BulkImport_RejectsFilesThatAreNotSpreadsheets()
    {
        using var content = new MultipartFormDataContent();
        content.Add(new ByteArrayContent([0x4D, 0x5A, 0x90, 0x00, 0x03]), "file", "students.xlsx"); // a Windows executable header

        using var response = await Admin.PostContentAsync("/api/v1/admin/students/import", content);

        response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task AuditLog_RecordsAdminActions_AndIsReadOnly()
    {
        await fixture.CreateUserAsync("audit.student", Roles.Student);
        (await fixture.LoginAsync("audit.student")).Dispose();

        using var response = await Admin.GetAsync("/api/v1/admin/audit-log?pageSize=100");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        text.ShouldContain("LOGIN_SUCCEEDED");
        text.ShouldNotContain(AuthApiFixture.Password);

        using var delete = await Admin.SendAsync(new HttpRequestMessage(HttpMethod.Delete, "/api/v1/admin/audit-log"));
        delete.StatusCode.ShouldBeOneOf(HttpStatusCode.NotFound, HttpStatusCode.MethodNotAllowed);
    }

    [Fact]
    public async Task Groups_CanBeCreated_AndStudentsAdded()
    {
        var student = await fixture.CreateUserAsync("group.student", Roles.Student);

        using var created = await Admin.PostAsync("/api/v1/admin/groups", new { name = "ТЭ-25-1", admissionYear = 2025 });
        created.StatusCode.ShouldBe(HttpStatusCode.Created);
        var groupId = (await ApiClient.JsonAsync(created)).GetProperty("id").GetString();

        using var added = await Admin.PostAsync($"/api/v1/admin/groups/{groupId}/members", new { studentIds = new[] { student.Id } });
        added.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ApiClient.JsonAsync(added)).GetProperty("memberCount").GetInt32().ShouldBe(1);
    }

    [Fact]
    public async Task AuditLog_ExportsCsv_WithFilters()
    {
        using (var created = await Admin.PostAsync("/api/v1/admin/users",
                   new { role = Roles.Student, fullName = "Export Student", userName = "audit.export", preferredLanguage = "en" }))
        {
            created.StatusCode.ShouldBe(HttpStatusCode.Created);
        }

        using var response = await Admin.GetAsync("/api/v1/admin/audit-log/export?action=USER_CREATED");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Content.Headers.ContentType!.MediaType.ShouldBe("text/csv");
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
        var text = await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken);
        text.ShouldStartWith("time_utc,actor,action,entity_type,entity_id,details");
        text.ShouldContain("USER_CREATED");
        text.ShouldNotContain("LOGIN_SUCCEEDED");
    }

    [Fact]
    public async Task UserList_FiltersLockedOut_AndSorts()
    {
        await fixture.CreateUserAsync("sort.aaa", Roles.Student);
        await fixture.CreateUserAsync("sort.zzz", Roles.Student);

        using var descending = await Admin.GetAsync("/api/v1/admin/users?search=sort.&sort=-name&isLockedOut=false");
        descending.StatusCode.ShouldBe(HttpStatusCode.OK);
        var names = (await ApiClient.JsonAsync(descending)).GetProperty("items").EnumerateArray()
            .Select(u => u.GetProperty("fullName").GetString()!).ToList();
        names.Count.ShouldBe(2);
        names.ShouldBe(names.OrderByDescending(n => n, StringComparer.Ordinal).ToList());

        using var locked = await Admin.GetAsync("/api/v1/admin/users?search=sort.&isLockedOut=true");
        (await ApiClient.JsonAsync(locked)).GetProperty("totalCount").GetInt32().ShouldBe(0);
    }

    [Fact]
    public async Task ModuleList_IsAdminOnly()
    {
        using var response = await Admin.GetAsync("/api/v1/admin/modules");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await ApiClient.JsonAsync(response)).GetProperty("items").ValueKind.ShouldBe(System.Text.Json.JsonValueKind.Array);

        await fixture.CreateUserAsync("modules.student", Roles.Student);
        using var student = await fixture.LoginAsync("modules.student");
        using var forbidden = await student.GetAsync("/api/v1/admin/modules");
        forbidden.StatusCode.ShouldBe(HttpStatusCode.Forbidden);
    }

    [Fact]
    public async Task Overview_ReturnsCounts()
    {
        using var response = await Admin.GetAsync("/api/v1/admin/overview");
        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    private static string ToLetters(int value)
    {
        // Distinct Cyrillic suffixes so every row is a different person.
        const string alphabet = "абвгдежзиклмнопрстуф";
        return string.Concat(alphabet[value / 20 % 20], alphabet[value % 20]);
    }
}
