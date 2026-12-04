using Microsoft.Data.SqlClient;

namespace ApecShield.IntegrationTests.Infrastructure;

/// <summary>
/// SQL Server used by integration tests: LocalDB by default, or the server in the
/// <c>APECSHIELD_TEST_SQL</c> environment variable (e.g. a Docker container in CI).
/// </summary>
internal static class TestDatabase
{
    private const string EnvironmentVariable = "APECSHIELD_TEST_SQL";
    private const string LocalDb = @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";

    public static string ConnectionStringFor(string databaseName)
    {
        var server = SqlServerContainer.Enabled
            ? SqlServerContainer.ConnectionString
              ?? throw new InvalidOperationException("The SQL Server test container has not started.")
            : Environment.GetEnvironmentVariable(EnvironmentVariable);
        var builder = new SqlConnectionStringBuilder(string.IsNullOrWhiteSpace(server) ? LocalDb : server)
        {
            InitialCatalog = databaseName,
            MultipleActiveResultSets = false,
        };
        return builder.ConnectionString;
    }
}
