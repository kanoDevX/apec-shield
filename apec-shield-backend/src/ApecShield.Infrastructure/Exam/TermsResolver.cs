using ApecShield.Domain.Accommodations;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Loads what <see cref="AttemptTerms.Resolve"/> needs for one student: their own overrides, their group's
/// overrides and their accommodation (F09), in three queries for any number of tests.
/// </summary>
internal sealed class TermsResolver(ApecShieldDbContext db)
{
    public async Task<AttemptTerms> ResolveAsync(Test test, Guid studentId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(test);
        return (await LoadAsync(studentId, [test.Id], cancellationToken)).For(test);
    }

    public async Task<StudentTerms> LoadAsync(Guid studentId, IReadOnlyCollection<Guid> testIds, CancellationToken cancellationToken)
    {
        var groupIds = await db.StudentGroups.AsNoTracking()
            .Where(g => !g.IsArchived && g.Members.Any(m => m.StudentId == studentId))
            .Select(g => g.Id)
            .ToListAsync(cancellationToken);
        var overrides = await db.TestOverrides.AsNoTracking()
            .Where(o => testIds.Contains(o.TestId)
                && (o.StudentId == studentId || (o.GroupId != null && groupIds.Contains(o.GroupId.Value))))
            .ToListAsync(cancellationToken);
        var accommodation = await db.StudentAccommodations.AsNoTracking()
            .SingleOrDefaultAsync(a => a.StudentId == studentId, cancellationToken);
        return new StudentTerms(overrides, accommodation);
    }

    /// <summary>The loaded overrides and accommodation of one student.</summary>
    internal sealed class StudentTerms(IReadOnlyList<TestOverride> overrides, StudentAccommodation? accommodation)
    {
        public AttemptTerms For(Test test)
        {
            ArgumentNullException.ThrowIfNull(test);
            return AttemptTerms.Resolve(test,
                overrides.FirstOrDefault(o => o.TestId == test.Id && o.StudentId is not null),
                overrides.FirstOrDefault(o => o.TestId == test.Id && o.GroupId is not null),
                accommodation);
        }
    }
}
