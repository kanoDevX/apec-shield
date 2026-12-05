using ApecShield.Application.Common.Abstractions;
using ApecShield.Domain.Academic;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence.Configurations;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Persistence;

/// <summary>SQL Server row-level security and database-level invariants (backend prompt 02 acceptance criteria).</summary>
public sealed class RowLevelSecurityTests(SqlServerDatabaseFixture database)
    : IClassFixture<SqlServerDatabaseFixture>, IAsyncLifetime
{
    private AppUser _teacherA = null!;
    private AppUser _teacherB = null!;
    private AppUser _student = null!;
    private AppUser _otherStudent = null!;
    private Module _moduleA = null!;
    private Module _moduleB = null!;
    private Test _testA = null!;

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        _teacherA = await database.CreateUserAsync($"teacher.a.{suffix}");
        _teacherB = await database.CreateUserAsync($"teacher.b.{suffix}");
        _student = await database.CreateUserAsync($"student.{suffix}");
        _otherStudent = await database.CreateUserAsync($"student.other.{suffix}");

        var now = DateTimeOffset.UtcNow;
        await using (var db = database.As(_teacherA, Roles.Teacher))
        {
            _moduleA = Module.Create(_teacherA.Id, "Drilling", "DR-1", null, AcademicDefaults.SemesterId);
            db.Modules.Add(_moduleA);
            _moduleA.AssignStudent(_student.Id, _teacherA.Id, now);

            _testA = Test.Create(_moduleA.Id, new TestSettings("Midterm", ContentLanguage.En, 30, now.AddHours(-1), now.AddDays(1)));
            _testA.AddQuestion(new QuestionContent(QuestionType.TrueFalse, "Water is incompressible", 1,
                AnswerKey: new TrueFalseKey(false)));
            _testA.Publish(now);
            db.Tests.Add(_testA);
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = database.As(_teacherB, Roles.Teacher))
        {
            _moduleB = Module.Create(_teacherB.Id, "Geology", "GE-1", null, AcademicDefaults.SemesterId);
            db.Modules.Add(_moduleB);
            await db.SaveChangesAsync(Ct);
        }
    }

    public ValueTask DisposeAsync() => ValueTask.CompletedTask;

    [Fact]
    public async Task Teacher_CannotSeeAnotherTeachersModule_EvenWithRawSql()
    {
        await using var db = database.As(_teacherA, Roles.Teacher);

        var rawIds = await db.Database.SqlQuery<Guid>($"SELECT [Id] AS [Value] FROM [dbo].[Modules]").ToListAsync(Ct);
        var linqIds = await db.Modules.Select(m => m.Id).ToListAsync(Ct);

        rawIds.ShouldContain(_moduleA.Id);
        rawIds.ShouldNotContain(_moduleB.Id);
        linqIds.ShouldNotContain(_moduleB.Id);
        (await db.Modules.CountAsync(m => m.Id == _moduleB.Id, Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task Teacher_CannotInsertTestIntoAnotherTeachersModule()
    {
        await using var db = database.As(_teacherA, Roles.Teacher);
        var now = DateTimeOffset.UtcNow;
        db.Tests.Add(Test.Create(_moduleB.Id, new TestSettings("Intrusion", ContentLanguage.En, 10, now, now.AddDays(1))));

        var ex = await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));

        ex.InnerException.ShouldBeOfType<SqlException>().Number.ShouldBe(33504); // block predicate violated
    }

    [Fact]
    public async Task Teacher_CannotTakeOverAModuleByChangingItsOwner()
    {
        await using var db = database.As(_teacherA, Roles.Teacher);
        var affected = await db.Database.ExecuteSqlAsync(
            $"UPDATE [dbo].[Modules] SET [OwnerTeacherId] = {_teacherA.Id} WHERE [Id] = {_moduleB.Id}", Ct);

        affected.ShouldBe(0, "the filter predicate hides module B from teacher A");
    }

    [Fact]
    public async Task Student_SeesAssignedModuleAndItsTests_ButNotOthers()
    {
        await using (var db = database.As(_student, Roles.Student))
        {
            (await db.Modules.Select(m => m.Id).ToListAsync(Ct)).ShouldBe([_moduleA.Id]);
            (await db.Tests.CountAsync(t => t.ModuleId == _moduleA.Id, Ct)).ShouldBe(1);
            (await db.Questions.CountAsync(q => q.TestId == _testA.Id, Ct)).ShouldBe(1);
        }

        await using (var db = database.As(_otherStudent, Roles.Student))
        {
            (await db.Modules.CountAsync(Ct)).ShouldBe(0);
            (await db.Tests.CountAsync(Ct)).ShouldBe(0);
            (await db.Questions.CountAsync(Ct)).ShouldBe(0);
        }
    }

    [Fact]
    public async Task Student_CannotModifyTestContent()
    {
        await using var db = database.As(_student, Roles.Student);

        var ex = await Should.ThrowAsync<SqlException>(() => db.Database.ExecuteSqlAsync(
            $"UPDATE [dbo].[Tests] SET [Title] = N'hacked' WHERE [Id] = {_testA.Id}", Ct));

        ex.Number.ShouldBe(33504);
    }

    [Fact]
    public async Task Anonymous_SeesNoProtectedRows()
    {
        await using var db = database.CreateContext(DbSessionValues.Anonymous);

        (await db.Database.SqlQuery<int>($"SELECT COUNT(*) AS [Value] FROM [dbo].[Modules]").SingleAsync(Ct)).ShouldBe(0);
        (await db.Tests.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task Admin_SeesEverything()
    {
        var admin = await database.CreateUserAsync($"admin.{Guid.NewGuid():N}");
        await using var db = database.As(admin, Roles.Admin);

        var ids = await db.Modules.Select(m => m.Id).ToListAsync(Ct);

        ids.ShouldContain(_moduleA.Id);
        ids.ShouldContain(_moduleB.Id);
    }

    [Fact]
    public async Task Attempts_AreVisibleToTheirStudentAndTheOwningTeacherOnly()
    {
        var attemptId = await StartAttemptAsync(_student, attemptNumber: 1);

        await using (var db = database.As(_student, Roles.Student))
        {
            (await db.Attempts.AnyAsync(a => a.Id == attemptId, Ct)).ShouldBeTrue();
            (await db.AttemptQuestions.CountAsync(q => q.AttemptId == attemptId, Ct)).ShouldBe(1);
        }

        await using (var db = database.As(_teacherA, Roles.Teacher))
        {
            (await db.Attempts.AnyAsync(a => a.Id == attemptId, Ct)).ShouldBeTrue();
        }

        await using (var db = database.As(_teacherB, Roles.Teacher))
        {
            (await db.Attempts.AnyAsync(a => a.Id == attemptId, Ct)).ShouldBeFalse();
            (await db.AttemptQuestions.AnyAsync(q => q.AttemptId == attemptId, Ct)).ShouldBeFalse();
        }

        await using (var db = database.As(_otherStudent, Roles.Student))
        {
            (await db.Attempts.AnyAsync(a => a.Id == attemptId, Ct)).ShouldBeFalse();
        }
    }

    [Fact]
    public async Task Student_CannotCreateAnAttemptForSomeoneElse()
    {
        await using var db = database.As(_otherStudent, Roles.Student);
        db.Attempts.Add(NewAttempt(_student, attemptNumber: 7));

        var ex = await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));

        ex.InnerException.ShouldBeOfType<SqlException>().Number.ShouldBe(33504);
    }

    [Fact]
    public async Task SecondActiveAttempt_ViolatesTheFilteredUniqueIndex()
    {
        var student = await database.CreateUserAsync($"student.dup.{Guid.NewGuid():N}");
        await StartAttemptAsync(student, attemptNumber: 1);

        await using var db = database.AsSystem();
        db.Attempts.Add(NewAttempt(student, attemptNumber: 2));

        var ex = await Should.ThrowAsync<DbUpdateException>(() => db.SaveChangesAsync(Ct));

        var sql = ex.InnerException.ShouldBeOfType<SqlException>();
        sql.Number.ShouldBeOneOf(2601, 2627);
        sql.Message.ShouldContain(AttemptConfiguration.OneActiveAttemptIndex);
    }

    [Fact]
    public async Task FinishedAttempt_AllowsANewActiveAttempt()
    {
        var student = await database.CreateUserAsync($"student.next.{Guid.NewGuid():N}");
        var first = await StartAttemptAsync(student, attemptNumber: 1);

        await using (var db = database.AsSystem())
        {
            var attempt = await db.Attempts.SingleAsync(a => a.Id == first, Ct);
            attempt.Submit(DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(Ct);
        }

        await StartAttemptAsync(student, attemptNumber: 2);
    }

    [Fact]
    public async Task Answers_RoundTripAsPolymorphicJson()
    {
        var student = await database.CreateUserAsync($"student.json.{Guid.NewGuid():N}");
        var attemptId = await StartAttemptAsync(student, attemptNumber: 1);

        await using (var db = database.AsSystem())
        {
            var attempt = await db.Attempts.Include(a => a.Questions).SingleAsync(a => a.Id == attemptId, Ct);
            attempt.QuestionAt(1).SetAnswer(QuestionType.TrueFalse, new TrueFalseAnswer(false), DateTimeOffset.UtcNow);
            await db.SaveChangesAsync(Ct);
        }

        await using (var db = database.AsSystem())
        {
            var slot = await db.AttemptQuestions.AsNoTracking().SingleAsync(q => q.AttemptId == attemptId, Ct);
            slot.Answer.ShouldBe(new TrueFalseAnswer(false));
            var raw = await db.Database
                .SqlQuery<string>($"SELECT [AnswerJson] AS [Value] FROM [dbo].[AttemptQuestions] WHERE [AttemptId] = {attemptId}")
                .SingleAsync(Ct);
            raw.ShouldBe("{\"type\":\"trueFalse\",\"value\":false}");
        }
    }

    [Fact]
    public async Task OptimisticConcurrency_RejectsStaleUpdates()
    {
        await using var first = database.As(_teacherA, Roles.Teacher);
        await using var second = database.As(_teacherA, Roles.Teacher);
        var a = await first.Modules.SingleAsync(m => m.Id == _moduleA.Id, Ct);
        var b = await second.Modules.SingleAsync(m => m.Id == _moduleA.Id, Ct);

        a.UpdateDetails("Drilling I", "DR-1", null);
        await first.SaveChangesAsync(Ct);
        b.UpdateDetails("Drilling II", "DR-1", null);

        await Should.ThrowAsync<DbUpdateConcurrencyException>(() => second.SaveChangesAsync(Ct));
    }

    [Fact]
    public async Task SessionContext_DoesNotLeakBetweenPooledConnections()
    {
        // One-connection pool: the second context is guaranteed to reuse the first one's physical connection.
        var pooled = new SqlConnectionStringBuilder(database.ConnectionString) { MaxPoolSize = 1 }.ConnectionString;

        await using (var teacher = database.CreateContext(new DbSessionValues(_teacherA.Id, Roles.Teacher), pooled))
        {
            (await teacher.Modules.CountAsync(Ct)).ShouldBeGreaterThan(0);
        }

        await using var anonymous = database.CreateContext(DbSessionValues.Anonymous, pooled);
        var leakedUser = await anonymous.Database
            .SqlQuery<string>($"SELECT CAST(SESSION_CONTEXT(N'UserId') AS nvarchar(36)) AS [Value]")
            .SingleAsync(Ct);

        leakedUser.ShouldBeNull();
        (await anonymous.Modules.CountAsync(Ct)).ShouldBe(0);
    }

    [Fact]
    public async Task AuditableTimestamps_AreFilledOnInsertAndUpdate()
    {
        await using var db = database.As(_teacherA, Roles.Teacher);
        var module = await db.Modules.SingleAsync(m => m.Id == _moduleA.Id, Ct);

        module.CreatedAt.ShouldNotBe(default);
        module.UpdateDetails("Drilling (updated)", "DR-1", "desc");
        await db.SaveChangesAsync(Ct);

        module.UpdatedAt.ShouldNotBeNull();
    }

    private Attempt NewAttempt(AppUser student, int attemptNumber)
    {
        var now = DateTimeOffset.UtcNow;
        return Attempt.Start(new AttemptStart(_testA.Id, student.Id, attemptNumber, now, now.AddMinutes(30),
            new string('f', 64), [new AttemptQuestionSeed(_testA.Questions[0].Id, null)]));
    }

    private async Task<Guid> StartAttemptAsync(AppUser student, int attemptNumber)
    {
        await using var db = database.AsSystem();
        await using (var assign = database.As(_teacherA, Roles.Teacher))
        {
            var module = await assign.Modules.Include(m => m.Students).SingleAsync(m => m.Id == _moduleA.Id, Ct);
            if (module.AssignStudent(student.Id, _teacherA.Id, DateTimeOffset.UtcNow))
            {
                await assign.SaveChangesAsync(Ct);
            }
        }

        var attempt = NewAttempt(student, attemptNumber);
        db.Attempts.Add(attempt);
        await db.SaveChangesAsync(Ct);
        return attempt.Id;
    }
}
