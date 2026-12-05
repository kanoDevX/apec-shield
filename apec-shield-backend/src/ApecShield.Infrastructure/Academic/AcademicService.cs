using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Academic;
using ApecShield.Domain.Academic;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Academic;

/// <summary>Academic years and semesters (F14). Archiving a semester archives its modules in the same transaction.</summary>
internal sealed class AcademicService(ApecShieldDbContext db, TimeProvider time, IAuditLogger audit) : IAcademicService
{
    private const string YearEntity = "AcademicYear";
    private const string SemesterEntity = "Semester";

    public async Task<IReadOnlyList<AcademicYearDto>> ListYearsAsync(CancellationToken cancellationToken)
    {
        var years = await db.AcademicYears.AsNoTracking().OrderByDescending(y => y.StartsOn).ToListAsync(cancellationToken);
        var semesters = await ListSemestersAsync(cancellationToken);
        return years.Select(y => ToDto(y, semesters)).ToList();
    }

    public async Task<IReadOnlyList<SemesterDto>> ListSemestersAsync(CancellationToken cancellationToken)
    {
        var today = Today();
        var rows = await (from s in db.Semesters.AsNoTracking()
                          join y in db.AcademicYears on s.AcademicYearId equals y.Id
                          orderby s.StartsOn descending
                          select new
                          {
                              Semester = s,
                              YearName = y.Name,
                              Modules = db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).Count(m => m.SemesterId == s.Id),
                          }).ToListAsync(cancellationToken);
        return rows.Select(r => ToDto(r.Semester, r.YearName, r.Modules, today)).ToList();
    }

    public async Task<Result<AcademicYearDto>> CreateYearAsync(SaveAcademicYearRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await YearNameTakenAsync(request.Name, null, cancellationToken))
        {
            return Error.Conflict(AcademicErrors.YearNameTakenCode);
        }

        var year = AcademicYear.Create(request.Name, request.StartsOn, request.EndsOn);
        db.AcademicYears.Add(year);
        audit.Add(AuditActions.AcademicYearCreated, YearEntity, year.Id.ToString(), new { year.Name, year.StartsOn, year.EndsOn });
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(year, []);
    }

    public async Task<Result<AcademicYearDto>> UpdateYearAsync(Guid id, SaveAcademicYearRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var year = await db.AcademicYears.SingleOrDefaultAsync(y => y.Id == id, cancellationToken);
        if (year is null)
        {
            return Error.NotFound(AcademicErrors.YearNotFoundCode);
        }

        if (await YearNameTakenAsync(request.Name, id, cancellationToken))
        {
            return Error.Conflict(AcademicErrors.YearNameTakenCode);
        }

        var outside = await db.Semesters.AnyAsync(s => s.AcademicYearId == id
            && (s.StartsOn < request.StartsOn || s.EndsOn > request.EndsOn), cancellationToken);
        if (outside)
        {
            return Error.Validation(AcademicErrors.SemesterOutsideYearCode, [new FieldError("startsOn", AcademicErrors.SemesterOutsideYearCode)]);
        }

        var before = new { year.Name, year.StartsOn, year.EndsOn };
        year.Update(request.Name, request.StartsOn, request.EndsOn);
        audit.Add(AuditActions.AcademicYearUpdated, YearEntity, id.ToString(), new { before, after = new { year.Name, year.StartsOn, year.EndsOn } });
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(year, await ListSemestersAsync(cancellationToken));
    }

    public async Task<Result> DeleteYearAsync(Guid id, CancellationToken cancellationToken)
    {
        var year = await db.AcademicYears.SingleOrDefaultAsync(y => y.Id == id, cancellationToken);
        if (year is null)
        {
            return Error.NotFound(AcademicErrors.YearNotFoundCode);
        }

        if (await db.Semesters.AnyAsync(s => s.AcademicYearId == id, cancellationToken))
        {
            return Error.Conflict(AcademicErrors.YearInUseCode);
        }

        db.AcademicYears.Remove(year);
        audit.Add(AuditActions.AcademicYearDeleted, YearEntity, id.ToString(), new { year.Name });
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<SemesterDto>> CreateSemesterAsync(SaveSemesterRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await CheckSemesterAsync(request, null, cancellationToken) is { } error)
        {
            return error;
        }

        var semester = Semester.Create(request.AcademicYearId, request.Term, request.Name, request.StartsOn, request.EndsOn);
        db.Semesters.Add(semester);
        audit.Add(AuditActions.SemesterCreated, SemesterEntity, semester.Id.ToString(),
            new { semester.AcademicYearId, semester.Name, semester.Term, semester.StartsOn, semester.EndsOn });
        await db.SaveChangesAsync(cancellationToken);
        return await GetSemesterAsync(semester.Id, cancellationToken);
    }

    public async Task<Result<SemesterDto>> UpdateSemesterAsync(Guid id, SaveSemesterRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var semester = await db.Semesters.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (semester is null)
        {
            return Error.NotFound(AcademicErrors.SemesterNotFoundCode);
        }

        if (await CheckSemesterAsync(request, id, cancellationToken) is { } error)
        {
            return error;
        }

        if (semester.AcademicYearId != request.AcademicYearId)
        {
            return Error.Validation("SEMESTER_YEAR_LOCKED", [new FieldError("academicYearId", "SEMESTER_YEAR_LOCKED")]);
        }

        var before = new { semester.Name, semester.Term, semester.StartsOn, semester.EndsOn };
        semester.Update(request.Term, request.Name, request.StartsOn, request.EndsOn);
        audit.Add(AuditActions.SemesterUpdated, SemesterEntity, id.ToString(),
            new { before, after = new { semester.Name, semester.Term, semester.StartsOn, semester.EndsOn } });
        await db.SaveChangesAsync(cancellationToken);
        return await GetSemesterAsync(id, cancellationToken);
    }

    public async Task<Result> DeleteSemesterAsync(Guid id, CancellationToken cancellationToken)
    {
        var semester = await db.Semesters.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (semester is null)
        {
            return Error.NotFound(AcademicErrors.SemesterNotFoundCode);
        }

        if (await db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).AnyAsync(m => m.SemesterId == id, cancellationToken))
        {
            return Error.Conflict(AcademicErrors.SemesterInUseCode);
        }

        db.Semesters.Remove(semester);
        audit.Add(AuditActions.SemesterDeleted, SemesterEntity, id.ToString(), new { semester.Name });
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<SemesterArchiveResultDto>> ArchiveSemesterAsync(Guid id, CancellationToken cancellationToken)
    {
        var semester = await db.Semesters.SingleOrDefaultAsync(s => s.Id == id, cancellationToken);
        if (semester is null)
        {
            return Error.NotFound(AcademicErrors.SemesterNotFoundCode);
        }

        semester.Archive(time.GetUtcNow());
        var modules = await db.Modules.Where(m => m.SemesterId == id).ToListAsync(cancellationToken);
        modules.ForEach(m => m.Archive());
        audit.Add(AuditActions.SemesterArchived, SemesterEntity, id.ToString(), new { semester.Name, modules = modules.Count });
        await db.SaveChangesAsync(cancellationToken);
        return new SemesterArchiveResultDto(id, modules.Count);
    }

    private async Task<Error?> CheckSemesterAsync(SaveSemesterRequest request, Guid? except, CancellationToken cancellationToken)
    {
        var year = await db.AcademicYears.AsNoTracking().SingleOrDefaultAsync(y => y.Id == request.AcademicYearId, cancellationToken);
        if (year is null)
        {
            return Error.Validation(AcademicErrors.YearNotFoundCode, [new FieldError("academicYearId", AcademicErrors.YearNotFoundCode)]);
        }

        if (!year.Covers(request.StartsOn, request.EndsOn))
        {
            return Error.Validation(AcademicErrors.SemesterOutsideYearCode, [new FieldError("startsOn", AcademicErrors.SemesterOutsideYearCode)]);
        }

        var name = request.Name.Trim();
        return await db.Semesters.AnyAsync(s => s.AcademicYearId == request.AcademicYearId && s.Name == name && s.Id != except,
            cancellationToken)
            ? Error.Conflict("SEMESTER_NAME_TAKEN")
            : null;
    }

    private async Task<Result<SemesterDto>> GetSemesterAsync(Guid id, CancellationToken cancellationToken) =>
        (await ListSemestersAsync(cancellationToken)).FirstOrDefault(s => s.Id == id) is { } dto
            ? dto
            : Error.NotFound(AcademicErrors.SemesterNotFoundCode);

    private Task<bool> YearNameTakenAsync(string name, Guid? except, CancellationToken cancellationToken)
    {
        var trimmed = name.Trim();
        return db.AcademicYears.AnyAsync(y => y.Name == trimmed && y.Id != except, cancellationToken);
    }

    private DateOnly Today() => DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);

    private static AcademicYearDto ToDto(AcademicYear year, IReadOnlyList<SemesterDto> semesters) =>
        new(year.Id, year.Name, year.StartsOn, year.EndsOn, semesters.Where(s => s.AcademicYearId == year.Id).ToList());

    private static SemesterDto ToDto(Semester s, string yearName, int modules, DateOnly today) =>
        new(s.Id, s.AcademicYearId, yearName, s.Term, s.Name, s.StartsOn, s.EndsOn, s.IsArchived, s.ArchivedAt,
            !s.IsArchived && s.Contains(today), modules);
}
