using ApecShield.Application.Common.Abstractions;
using ApecShield.Infrastructure.Identity;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Interceptors;
using ApecShield.Infrastructure.Persistence.Security;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.IntegrationTests.Persistence;

/// <summary>
/// Creates a throw-away database with all migrations (including row-level security) for one test
/// class, and drops it afterwards.
/// </summary>
public sealed class SqlServerDatabaseFixture : IAsyncLifetime
{
    public string ConnectionString { get; } = TestDatabase.ConnectionStringFor($"ApecShield_IT_{Guid.NewGuid():N}");

    public async ValueTask InitializeAsync()
    {
        await using var db = CreateContext(DbSessionValues.Anonymous with { Role = Roles.System });
        await db.Database.MigrateAsync();
    }

    public async ValueTask DisposeAsync()
    {
        await using var db = CreateContext(DbSessionValues.Anonymous);
        await db.Database.EnsureDeletedAsync();
    }

    /// <summary>A context whose connections carry the given session context (like a request of that user).</summary>
    public ApecShieldDbContext CreateContext(DbSessionValues session, string? connectionString = null)
    {
        var options = new DbContextOptionsBuilder<ApecShieldDbContext>()
            .UseSqlServer(connectionString ?? ConnectionString)
            .AddInterceptors(
                new SessionContextConnectionInterceptor(new FixedSessionSource(session)),
                new AuditableEntityInterceptor(TimeProvider.System))
            .Options;
        return new ApecShieldDbContext(options);
    }

    public ApecShieldDbContext AsSystem() => CreateContext(new DbSessionValues(null, Roles.System));

    public ApecShieldDbContext As(AppUser user, string role) => CreateContext(new DbSessionValues(user.Id, role));

    /// <summary>Creates a user directly (identity tables are not covered by row-level security).</summary>
    public async Task<AppUser> CreateUserAsync(string login)
    {
        var user = new AppUser
        {
            Id = Guid.NewGuid(),
            UserName = login,
            NormalizedUserName = login.ToUpperInvariant(),
            FullName = login,
            SecurityStamp = Guid.NewGuid().ToString("N"),
        };
        await using var db = AsSystem();
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private sealed class FixedSessionSource(DbSessionValues values) : IDbSessionContextSource
    {
        public DbSessionValues Current => values;
    }
}
