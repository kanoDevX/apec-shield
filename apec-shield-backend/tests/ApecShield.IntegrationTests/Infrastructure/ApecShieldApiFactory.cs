using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApecShield.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API in-memory with test-only secrets (generated per run, never committed).
/// </summary>
public class ApecShieldApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Settings applied on top of appsettings; override to add or remove values.</summary>
    protected virtual IDictionary<string, string?> TestSettings => new Dictionary<string, string?>(StringComparer.Ordinal)
    {
        ["Jwt:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ["AllowedHosts"] = "*",
        // The host never opens this database unless a test touches persistence.
        ["ConnectionStrings:ApecShield"] = TestDatabase.ConnectionStringFor("ApecShield_ApiHost"),
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        builder.UseEnvironment("Testing");
        foreach (var (key, value) in TestSettings)
        {
            builder.UseSetting(key, value);
        }
    }
}
