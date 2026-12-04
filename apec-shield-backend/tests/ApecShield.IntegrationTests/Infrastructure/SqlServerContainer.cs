using Testcontainers.MsSql;

[assembly: AssemblyFixture(typeof(ApecShield.IntegrationTests.Infrastructure.SqlServerContainer))]

namespace ApecShield.IntegrationTests.Infrastructure;

/// <summary>
/// Backend prompt 09 §1: with <c>APECSHIELD_TEST_CONTAINERS=1</c> (CI) the whole test assembly runs against one
/// throw-away SQL Server 2022 container (Testcontainers), so RLS and filtered indexes are exercised on the real
/// engine. Otherwise this fixture does nothing and LocalDB / <c>APECSHIELD_TEST_SQL</c> is used.
/// </summary>
public sealed class SqlServerContainer : IAsyncLifetime
{
    public const string EnvironmentVariable = "APECSHIELD_TEST_CONTAINERS";
    private const string Image = "mcr.microsoft.com/mssql/server:2022-latest";

    private MsSqlContainer? _container;

    /// <summary>Server connection string of the running container; null when containers are off.</summary>
    internal static string? ConnectionString { get; private set; }

    internal static bool Enabled =>
        string.Equals(Environment.GetEnvironmentVariable(EnvironmentVariable), "1", StringComparison.Ordinal);

    public async ValueTask InitializeAsync()
    {
        if (!Enabled)
        {
            return;
        }

        _container = new MsSqlBuilder(Image).Build();
        await _container.StartAsync(TestContext.Current.CancellationToken);
        ConnectionString = _container.GetConnectionString();
    }

    public async ValueTask DisposeAsync()
    {
        ConnectionString = null;
        if (_container is not null)
        {
            await _container.DisposeAsync();
        }
    }
}
