using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace ApecShield.Infrastructure.Persistence;

/// <summary>
/// Used only by the EF Core tools (<c>dotnet ef migrations add / bundle / database update</c>), so they never boot
/// the API (which refuses to start without production secrets). Interceptors are not needed for schema changes.
/// The connection comes from <c>APECSHIELD_MIGRATIONS_CONNECTION</c>, else the development LocalDB; a migrations
/// bundle is always run with an explicit <c>--connection</c> for the <c>apec_migrator</c> login.
/// </summary>
public sealed class ApecShieldDesignTimeDbContextFactory : IDesignTimeDbContextFactory<ApecShieldDbContext>
{
    public const string ConnectionVariable = "APECSHIELD_MIGRATIONS_CONNECTION";

    private const string DevelopmentConnection =
        @"Server=(localdb)\MSSQLLocalDB;Database=ApecShield;Trusted_Connection=True;TrustServerCertificate=True";

    public ApecShieldDbContext CreateDbContext(string[] args)
    {
        var connectionString = Environment.GetEnvironmentVariable(ConnectionVariable);
        var options = new DbContextOptionsBuilder<ApecShieldDbContext>()
            .UseSqlServer(string.IsNullOrWhiteSpace(connectionString) ? DevelopmentConnection : connectionString,
                sql => sql.CommandTimeout(600))
            .Options;
        return new ApecShieldDbContext(options);
    }
}
