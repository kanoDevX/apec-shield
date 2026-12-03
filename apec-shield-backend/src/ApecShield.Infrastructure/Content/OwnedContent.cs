using ApecShield.Application.Common.Abstractions;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Content;

/// <summary>
/// Ownership filters for teacher content. Every query starts here, so a foreign id behaves exactly
/// like a missing one (404). Row-level security enforces the same rule in SQL Server.
/// </summary>
internal sealed class OwnedContent(ApecShieldDbContext db, ICurrentUser currentUser)
{
    public Guid TeacherId => currentUser.RequiredUserId();

    public IQueryable<Test> Tests(bool includeArchived = true)
    {
        var teacherId = TeacherId;
        var tests = includeArchived ? db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly) : db.Tests;
        return tests.Where(t => db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly)
            .Any(m => m.Id == t.ModuleId && m.OwnerTeacherId == teacherId));
    }

    public Task<Test?> TestWithQuestionsAsync(Guid testId, CancellationToken cancellationToken) =>
        Tests().Include(t => t.Questions).ThenInclude(q => q.Options)
            .SingleOrDefaultAsync(t => t.Id == testId, cancellationToken);

    /// <summary>Whether the teacher owns this module and it is not archived (new content may be added).</summary>
    public Task<bool> IsActiveModuleAsync(Guid moduleId, CancellationToken cancellationToken)
    {
        var teacherId = TeacherId;
        return db.Modules.AnyAsync(m => m.Id == moduleId && m.OwnerTeacherId == teacherId, cancellationToken);
    }

    /// <summary>Whether the teacher owns this module (archived or not).</summary>
    public Task<bool> IsModuleAsync(Guid moduleId, CancellationToken cancellationToken)
    {
        var teacherId = TeacherId;
        return db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly)
            .AnyAsync(m => m.Id == moduleId && m.OwnerTeacherId == teacherId, cancellationToken);
    }

    public Task<bool> HasAttemptsAsync(Guid testId, CancellationToken cancellationToken) =>
        db.Attempts.AnyAsync(a => a.TestId == testId, cancellationToken);
}
