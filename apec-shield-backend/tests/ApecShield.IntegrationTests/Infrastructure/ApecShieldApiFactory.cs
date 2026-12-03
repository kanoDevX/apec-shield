using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace ApecShield.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API in-memory with test-only secrets (generated per run, never committed).
/// </summary>
public class ApecShieldApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Bootstrap secret configured for the test host.</summary>
    public const string BootstrapSecret = "integration-test-bootstrap-secret-0123456789";

    /// <summary>Uploaded files of this host; deleted when the host is disposed.</summary>
    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "apec-shield-tests", Guid.NewGuid().ToString("N"));

    /// <summary>Settings applied on top of appsettings; override to add or remove values.</summary>
    protected virtual IDictionary<string, string?> TestSettings => new Dictionary<string, string?>(StringComparer.Ordinal)
    {
        ["Jwt:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ["Security:IpHashKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ["Bootstrap:AdminSecret"] = BootstrapSecret,
        ["AllowedHosts"] = "*",
        ["FileStorage:RootPath"] = StorageRoot,
        // All test requests share one client address; the per-user login throttle (5/min) stays active.
        ["RateLimits:LoginPerIp"] = "10000",
        ["RateLimits:Api"] = "100000",
        // The host never opens this database unless a test touches persistence.
        ["ConnectionStrings:ApecShield"] = TestDatabase.ConnectionStringFor("ApecShield_ApiHost"),
    };

    protected override void Dispose(bool disposing)
    {
        base.Dispose(disposing);
        if (disposing && Directory.Exists(StorageRoot))
        {
            Directory.Delete(StorageRoot, recursive: true);
        }
    }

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
