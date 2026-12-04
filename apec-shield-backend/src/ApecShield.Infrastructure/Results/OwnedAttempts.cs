using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Results;

/// <summary>
/// Attempts of tests the signed-in teacher owns. Every teacher query and command on attempts starts here,
/// so another teacher's attempt id behaves exactly like a missing one (404); row-level security enforces
/// the same rule in SQL Server.
/// </summary>
internal sealed class OwnedAttempts(ApecShieldDbContext db, OwnedContent owned)
{
    public Guid TeacherId => owned.TeacherId;

    public IQueryable<Attempt> Query()
    {
        var tests = owned.Tests();
        return db.Attempts.Where(a => tests.Any(t => t.Id == a.TestId));
    }

    public Task<Attempt?> FindAsync(Guid attemptId, CancellationToken cancellationToken) =>
        Query().Include(a => a.Questions).SingleOrDefaultAsync(a => a.Id == attemptId, cancellationToken);

    public async Task<(string FullName, string UserName)> NameOfAsync(Guid userId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking().Where(u => u.Id == userId)
            .Select(u => new { u.FullName, u.UserName })
            .SingleOrDefaultAsync(cancellationToken);
        return user is null ? (string.Empty, string.Empty) : (user.FullName, user.UserName ?? string.Empty);
    }
}
