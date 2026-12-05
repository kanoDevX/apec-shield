using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Documents;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Gradebook;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Access;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Documents.Pdf;
using ApecShield.Infrastructure.Gradebook;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Documents;

/// <summary>
/// Loads the data of the exam record sheet and the student result sheet. Only modules where the caller may view
/// results are visible (others answer 404); the caller's row-level security applies to every query.
/// </summary>
internal sealed class DocumentDataLoader(ApecShieldDbContext db, ModuleAccess access, GradebookReader reader)
{
    public IQueryable<Module> Modules => access.Modules(ModulePermission.ViewResults);

    public async Task<Result<(Module Module, Test Test, ExamRecordData Data)>> ExamRecordAsync(Guid testId, CancellationToken cancellationToken)
    {
        var test = await VisibleTestAsync(testId, cancellationToken);
        if (test is null)
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        var module = await Modules.AsNoTracking().SingleAsync(m => m.Id == test.ModuleId, cancellationToken);
        var scale = await reader.ScaleOfAsync(module, cancellationToken);
        var aggregation = await AggregationAsync(module.Id, test.Id, cancellationToken);
        var attempts = await AttemptsAsync([test.Id], null, cancellationToken);
        var students = await reader.StudentsAsync(module.Id, cancellationToken);
        var rows = students.Select(s => new ExamRecordRow(s.FullName, s.GroupName,
            DocumentGrades.Line(attempts.Where(a => a.Fact.StudentId == s.Id).ToList(), aggregation, scale))).ToList();
        var data = new ExamRecordData(module.SubjectName, module.Code, await SemesterAsync(module, cancellationToken), test.Title,
            await TeachersAsync(module, cancellationToken), test.AvailableFrom, rows);
        return (module, test, data);
    }

    public async Task<Result<(Module Module, StudentSheetData Data)>> StudentSheetAsync(Guid moduleId, Guid studentId, Guid? testId,
        CancellationToken cancellationToken)
    {
        var module = await Modules.AsNoTracking().SingleOrDefaultAsync(m => m.Id == moduleId, cancellationToken);
        if (module is null)
        {
            return Error.NotFound(ModuleService.NotFoundCode);
        }

        var student = (await reader.StudentsAsync(module.Id, cancellationToken)).Find(s => s.Id == studentId);
        if (student is null)
        {
            return Error.NotFound(DocumentErrors.StudentNotInModuleCode);
        }

        var tests = await SheetTestsAsync(module.Id, testId, cancellationToken);
        if (testId is not null && tests.Count == 0)
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        var scale = await reader.ScaleOfAsync(module, cancellationToken);
        var attempts = await AttemptsAsync(tests.Select(t => t.TestId).ToList(), studentId, cancellationToken);
        var rows = tests.Select(t =>
        {
            var mine = attempts.Where(a => a.Fact.TestId == t.TestId).ToList();
            return new StudentSheetRow(t.Title, DocumentGrades.DateOf(mine), t.Weight, DocumentGrades.Line(mine, t.Aggregation, scale));
        }).ToList();
        var final = testId is null
            ? (await reader.LoadAsync(module, cancellationToken)).Students.FirstOrDefault(r => r.StudentId == studentId)?.Final
            : null;
        return (module, new StudentSheetData(student.FullName, student.UserName, student.GroupName, module.SubjectName, module.Code,
            await SemesterAsync(module, cancellationToken), testId is null, rows, final));
    }

    public Task<Test?> VisibleTestAsync(Guid testId, CancellationToken cancellationToken) =>
        db.Tests.AsNoTracking().IgnoreQueryFilters(QueryFilters.SoftDeleteOnly)
            .Where(t => t.Id == testId && Modules.Any(m => m.Id == t.ModuleId)).SingleOrDefaultAsync(cancellationToken);

    public async Task<string> SemesterAsync(Module module, CancellationToken cancellationToken) =>
        await db.Semesters.AsNoTracking().Where(s => s.Id == module.SemesterId).Select(s => s.Name).SingleOrDefaultAsync(cancellationToken)
        ?? string.Empty;

    private async Task<IReadOnlyList<string>> TeachersAsync(Module module, CancellationToken cancellationToken)
    {
        var owner = await db.Users.AsNoTracking().Where(u => u.Id == module.OwnerTeacherId).Select(u => u.FullName)
            .SingleOrDefaultAsync(cancellationToken);
        var others = await (from c in db.ModuleCollaborators.AsNoTracking()
                            join u in db.Users on c.TeacherId equals u.Id
                            where c.ModuleId == module.Id && c.Role != ModuleRole.Viewer
                            orderby u.FullName
                            select u.FullName).ToListAsync(cancellationToken);
        return owner is null ? others : [owner, .. others];
    }

    private async Task<GradeAggregation> AggregationAsync(Guid moduleId, Guid testId, CancellationToken cancellationToken) =>
        await db.GradebookItems.AsNoTracking().Where(i => i.ModuleId == moduleId && i.TestId == testId)
            .Select(i => (GradeAggregation?)i.Aggregation).SingleOrDefaultAsync(cancellationToken) ?? GradeAggregation.Best;

    /// <summary>One test (any non-practice test of the module) or the module's gradebook items in order.</summary>
    private Task<List<SheetTest>> SheetTestsAsync(Guid moduleId, Guid? testId, CancellationToken cancellationToken)
    {
        var tests = db.Tests.AsNoTracking().IgnoreQueryFilters(QueryFilters.SoftDeleteOnly);
        if (testId is { } id)
        {
            return (from t in tests
                    where t.Id == id && t.ModuleId == moduleId && t.Kind != TestKind.Practice
                    let item = db.GradebookItems.FirstOrDefault(i => i.ModuleId == moduleId && i.TestId == t.Id)
                    select new SheetTest(t.Id, t.Title, item == null ? null : item.Weight,
                        item == null ? GradeAggregation.Best : item.Aggregation)).ToListAsync(cancellationToken);
        }

        return (from i in db.GradebookItems.AsNoTracking()
                join t in tests on i.TestId equals t.Id
                where i.ModuleId == moduleId
                orderby i.Position, t.Title
                select new SheetTest(t.Id, t.Title, (decimal?)i.Weight, i.Aggregation)).ToListAsync(cancellationToken);
    }

    private Task<List<AttemptScore>> AttemptsAsync(List<Guid> testIds, Guid? studentId, CancellationToken cancellationToken) =>
        db.Attempts.AsNoTracking()
            .Where(a => testIds.Contains(a.TestId) && !a.IsPractice && a.Status != AttemptStatus.Voided)
            .Where(a => studentId == null || a.StudentId == studentId)
            .Select(a => new AttemptScore(
                new AttemptGradeFact(a.StudentId, a.TestId, a.AttemptNumber, a.Status, a.Percent, a.GradingStatus, a.ViolationCount),
                a.Score, a.MaxScore, a.StartedAt))
            .ToListAsync(cancellationToken);

    private sealed record SheetTest(Guid TestId, string Title, decimal? Weight, GradeAggregation Aggregation);
}
