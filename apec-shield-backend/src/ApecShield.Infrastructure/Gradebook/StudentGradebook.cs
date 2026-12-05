using ApecShield.Application.Features.Gradebook;
using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Gradebook;

/// <summary>
/// <c>GET /me/gradebook</c>: published items only. Row-level security limits the student to their own modules, attempts
/// and adjustment. The final grade appears once every item is published and the weights sum to 100.
/// </summary>
internal sealed class StudentGradebook(ApecShieldDbContext db, GradebookReader reader)
{
    public async Task<StudentGradebookDto> LoadAsync(Guid studentId, CancellationToken cancellationToken)
    {
        var modules = await db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).AsNoTracking()
            .Where(m => db.ModuleStudents.Any(s => s.ModuleId == m.Id && s.StudentId == studentId)
                && db.GradebookItems.Any(i => i.ModuleId == m.Id && i.GradesPublishedAt != null))
            .OrderBy(m => m.SubjectName)
            .ToListAsync(cancellationToken);
        var result = new List<StudentModuleGradesDto>(modules.Count);
        foreach (var module in modules)
        {
            result.Add(await ModuleAsync(module, studentId, cancellationToken));
        }

        return new StudentGradebookDto(result);
    }

    private async Task<StudentModuleGradesDto> ModuleAsync(Domain.Modules.Module module, Guid studentId, CancellationToken cancellationToken)
    {
        var scale = await reader.ScaleOfAsync(module, cancellationToken);
        var items = await (from i in db.GradebookItems.AsNoTracking()
                           join t in db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly) on i.TestId equals t.Id
                           where i.ModuleId == module.Id
                           orderby i.Position
                           select new { Item = i, t.Title }).ToListAsync(cancellationToken);
        var testIds = items.Select(i => i.Item.TestId).ToList();
        var attempts = await db.Attempts.AsNoTracking()
            .Where(a => a.StudentId == studentId && testIds.Contains(a.TestId) && !a.IsPractice && a.Status != AttemptStatus.Voided)
            .Select(a => new AttemptGradeFact(a.StudentId, a.TestId, a.AttemptNumber, a.Status, a.Percent, a.GradingStatus, a.ViolationCount))
            .ToListAsync(cancellationToken);
        var cells = items.Select(i => GradebookCalculator.Cell(i.Item.TestId, i.Item.Aggregation,
            attempts.Where(a => a.TestId == i.Item.TestId).ToList(), scale, appealOpen: false)).ToList();

        var published = items.Select((i, n) => (i, Cell: cells[n])).Where(x => x.i.Item.IsPublished)
            .Select(x => new StudentGradeItemDto(x.i.Item.TestId, x.i.Title, x.i.Item.Weight, x.Cell.Percent, x.Cell.Letter,
                x.i.Item.GradesPublishedAt!.Value))
            .ToList();
        GradeSummaryDto? final = null;
        if (items.TrueForAll(i => i.Item.IsPublished) && GradebookCalculator.IsFinal(items.Sum(i => i.Item.Weight)))
        {
            var adjusted = await db.GradeAdjustments.AsNoTracking().Where(a => a.ModuleId == module.Id && a.StudentId == studentId)
                .Select(a => a.AdjustedPercent).FirstOrDefaultAsync(cancellationToken);
            var weighted = GradebookCalculator.Weighted(items.Select((i, n) => (i.Item.Weight, cells[n].Percent)).ToList());
            final = GradebookCalculator.Summary(adjusted ?? weighted, scale);
        }

        var semester = await db.Semesters.AsNoTracking().Where(s => s.Id == module.SemesterId).Select(s => s.Name)
            .FirstOrDefaultAsync(cancellationToken);
        return new StudentModuleGradesDto(module.Id, module.SubjectName, module.Code, semester ?? string.Empty, published, final);
    }
}
