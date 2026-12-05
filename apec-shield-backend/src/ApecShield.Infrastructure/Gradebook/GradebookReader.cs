using ApecShield.Application.Features.Gradebook;
using ApecShield.Domain.Academic;
using ApecShield.Domain.Appeals;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Gradebook;
using ApecShield.Domain.Groups;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Gradebook;

/// <summary>Loads a module's gradebook (the caller's row-level security applies) and builds the matrix.</summary>
internal sealed class GradebookReader(ApecShieldDbContext db)
{
    public async Task<GradingScale> ScaleOfAsync(Module module, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(module);
        var scales = db.GradingScales.AsNoTracking();
        return await (module.GradingScaleId is { } id ? scales.Where(s => s.Id == id) : scales.Where(s => s.IsDefault))
                .FirstOrDefaultAsync(cancellationToken)
            ?? await scales.SingleAsync(s => s.Id == AcademicDefaults.GradingScaleId, cancellationToken);
    }

    public async Task<GradebookDto> LoadAsync(Module module, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(module);
        var scale = await ScaleOfAsync(module, cancellationToken);
        var items = await ItemsAsync(module.Id, cancellationToken);
        var testIds = items.Select(i => i.TestId).ToList();
        var students = await StudentsAsync(module.Id, cancellationToken);
        var attempts = await AttemptsAsync(testIds, cancellationToken);
        var openAppeals = (await db.Appeals.AsNoTracking()
                .Where(a => testIds.Contains(a.TestId) && a.Status == AppealStatus.Open)
                .Select(a => new { a.StudentId, a.TestId }).ToListAsync(cancellationToken))
            .Select(a => (a.StudentId, a.TestId)).ToHashSet();
        var adjustments = await db.GradeAdjustments.AsNoTracking().Where(a => a.ModuleId == module.Id)
            .ToDictionaryAsync(a => a.StudentId, cancellationToken);

        var weightTotal = items.Sum(i => i.Weight);
        var rows = students.Select(s =>
        {
            var cells = items.Select(i => GradebookCalculator.Cell(i.TestId, i.Aggregation,
                attempts.Where(a => a.StudentId == s.Id && a.TestId == i.TestId).ToList(), scale,
                openAppeals.Contains((s.Id, i.TestId)))).ToList();
            var weighted = GradebookCalculator.Weighted(items.Select((i, n) => (i.Weight, cells[n].Percent)).ToList());
            var adjustment = adjustments.GetValueOrDefault(s.Id);
            var final = adjustment?.AdjustedPercent ?? weighted;
            return new GradebookRowDto(s.Id, s.FullName, s.UserName, s.GroupName, cells, weighted,
                adjustment?.AdjustedPercent is not null, adjustment?.AdjustedPercent, adjustment?.Comment,
                GradebookCalculator.Summary(final, scale));
        }).ToList();

        var warnings = GradebookCalculator.IsFinal(weightTotal) ? [] : new List<string> { GradebookErrors.WeightsNot100Code };
        return new GradebookDto(module.Id, GradingScaleService.ToDto(scale, 0), weightTotal, warnings.Count == 0, warnings, items, rows);
    }

    private Task<List<GradebookItemDto>> ItemsAsync(Guid moduleId, CancellationToken cancellationToken) =>
        (from i in db.GradebookItems.AsNoTracking()
         join t in db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly) on i.TestId equals t.Id
         where i.ModuleId == moduleId
         orderby i.Position, t.Title
         select new GradebookItemDto(t.Id, t.Title, t.Kind, i.Weight, i.Aggregation, i.Position, i.GradesPublishedAt))
        .ToListAsync(cancellationToken);

    public async Task<List<StudentLine>> StudentsAsync(Guid moduleId, CancellationToken cancellationToken)
    {
        var rows = await (from s in db.ModuleStudents.AsNoTracking()
                          join u in db.Users on s.StudentId equals u.Id
                          where s.ModuleId == moduleId
                          select new
                          {
                              u.Id,
                              u.FullName,
                              UserName = u.UserName!,
                              GroupName = (from gm in db.Set<StudentGroupMember>()
                                           join g in db.StudentGroups on gm.GroupId equals g.Id
                                           where gm.StudentId == u.Id
                                           orderby g.Name
                                           select g.Name).FirstOrDefault(),
                          }).ToListAsync(cancellationToken);
        return rows.OrderBy(r => r.FullName, StringComparer.CurrentCulture)
            .Select(r => new StudentLine(r.Id, r.FullName, r.UserName, r.GroupName)).ToList();
    }

    private Task<List<AttemptGradeFact>> AttemptsAsync(List<Guid> testIds, CancellationToken cancellationToken) =>
        db.Attempts.AsNoTracking()
            .Where(a => testIds.Contains(a.TestId) && !a.IsPractice && a.Status != AttemptStatus.Voided)
            .Select(a => new AttemptGradeFact(a.StudentId, a.TestId, a.AttemptNumber, a.Status, a.Percent, a.GradingStatus, a.ViolationCount))
            .ToListAsync(cancellationToken);

    internal sealed record StudentLine(Guid Id, string FullName, string UserName, string? GroupName);
}
