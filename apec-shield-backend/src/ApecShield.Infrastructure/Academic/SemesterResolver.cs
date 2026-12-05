using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Academic;
using ApecShield.Domain.Academic;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Academic;

/// <summary>Picks and checks the semester of a module (F14).</summary>
internal sealed class SemesterResolver(ApecShieldDbContext db, TimeProvider time)
{
    /// <summary>The open semester that contains today, else the latest open one; <c>null</c> when none exists.</summary>
    public async Task<Guid?> CurrentAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(time.GetUtcNow().UtcDateTime);
        var open = db.Semesters.AsNoTracking().Where(s => !s.IsArchived);
        return await open.Where(s => s.StartsOn <= today && s.EndsOn >= today).OrderBy(s => s.StartsOn)
                .Select(s => (Guid?)s.Id).FirstOrDefaultAsync(cancellationToken)
            ?? await open.OrderByDescending(s => s.StartsOn).Select(s => (Guid?)s.Id).FirstOrDefaultAsync(cancellationToken);
    }

    /// <summary>The requested semester (it must exist and be open) or, when none is given, the current one.</summary>
    public async Task<Result<Guid>> ResolveAsync(Guid? requested, CancellationToken cancellationToken)
    {
        if (requested is not { } id)
        {
            return await CurrentAsync(cancellationToken) is { } current
                ? current
                : Error.Conflict(AcademicErrors.NoSemesterCode, "Ask an administrator to create a semester.");
        }

        var semester = await db.Semesters.AsNoTracking().Where(s => s.Id == id).Select(s => new { s.IsArchived })
            .SingleOrDefaultAsync(cancellationToken);
        if (semester is null)
        {
            return Error.Validation(AcademicErrors.SemesterNotFoundCode, [new FieldError("semesterId", AcademicErrors.SemesterNotFoundCode)]);
        }

        return semester.IsArchived ? Error.Conflict(Semester.ArchivedCode) : id;
    }
}
