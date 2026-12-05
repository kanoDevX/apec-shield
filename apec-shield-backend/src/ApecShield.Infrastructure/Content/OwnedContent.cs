using ApecShield.Application.Common.Results;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Access;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Content;

/// <summary>
/// Access filters for teacher content: tests of modules the teacher owns or collaborates on (F15). Every query starts
/// here, so a foreign id behaves exactly like a missing one (404). The permission a request needs (edit, grade, …) is
/// checked by the endpoint before the service runs; row-level security enforces the same rules in SQL Server.
/// </summary>
internal sealed class OwnedContent(ApecShieldDbContext db, ModuleAccess access)
{
    public Guid TeacherId => access.TeacherId;

    public IQueryable<Test> Tests(bool includeArchived = true) => Tests(ModulePermission.View, includeArchived);

    public IQueryable<Test> Tests(ModulePermission permission, bool includeArchived = true)
    {
        var modules = access.Modules(permission);
        var tests = includeArchived ? db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly) : db.Tests;
        return tests.Where(t => modules.Any(m => m.Id == t.ModuleId));
    }

    public Task<Test?> TestWithQuestionsAsync(Guid testId, CancellationToken cancellationToken) =>
        Tests().Include(t => t.Questions).ThenInclude(q => q.Options).Include(t => t.DrawRules).Include(t => t.AllowedNetworks)
            .AsSplitQuery()
            .SingleOrDefaultAsync(t => t.Id == testId, cancellationToken);

    /// <summary>
    /// A test whose questions and draw rules may change: a draft. A published test without attempts can be
    /// unpublished first; once students have taken it, its content is frozen.
    /// </summary>
    public async Task<Result<Test>> EditableTestAsync(Guid testId, CancellationToken cancellationToken)
    {
        var test = await TestWithQuestionsAsync(testId, cancellationToken);
        if (test is null || test.IsArchived)
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        if (test.Status == TestStatus.Draft)
        {
            return test;
        }

        return await HasAttemptsAsync(testId, cancellationToken)
            ? Error.Conflict(TestService.LockedCode)
            : Error.Conflict("TEST_NOT_DRAFT", "Unpublish the test before editing its questions.");
    }

    /// <summary>Whether the teacher may add content to this module (owner or Editor) and it is not archived.</summary>
    public Task<bool> IsActiveModuleAsync(Guid moduleId, CancellationToken cancellationToken) =>
        access.Modules(ModulePermission.EditContent, includeArchived: false).AnyAsync(m => m.Id == moduleId, cancellationToken);

    /// <summary>Whether the teacher sees this module (owner or any collaborator; archived or not).</summary>
    public Task<bool> IsModuleAsync(Guid moduleId, CancellationToken cancellationToken) =>
        access.Modules().AnyAsync(m => m.Id == moduleId, cancellationToken);

    public Task<bool> HasAttemptsAsync(Guid testId, CancellationToken cancellationToken) =>
        db.Attempts.AnyAsync(a => a.TestId == testId, cancellationToken);
}
