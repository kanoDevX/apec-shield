using System.Security.Cryptography;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace ApecShield.IntegrationTests.Infrastructure;

/// <summary>
/// Hosts the real API in-memory with test-only secrets (generated per run, never committed).
/// </summary>
public class ApecShieldApiFactory : WebApplicationFactory<Program>
{
    /// <summary>Bootstrap secret configured for the test host.</summary>
    public const string BootstrapSecret = "integration-test-bootstrap-secret-0123456789";

    /// <summary>API → AI signing secret of this host (the stub AI service verifies requests with it).</summary>
    public string AiInboundSecret { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    /// <summary>AI → API callback secret of this host (tests sign callbacks with it).</summary>
    public string AiCallbackSecret { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    /// <summary>Previous AI → API callback secret (key id <c>ai-0</c>), accepted during a rotation window.</summary>
    public string AiPreviousCallbackSecret { get; } = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));

    /// <summary>Uploaded files of this host; deleted when the host is disposed.</summary>
    public string StorageRoot { get; } = Path.Combine(Path.GetTempPath(), "apec-shield-tests", Guid.NewGuid().ToString("N"));

    /// <summary>Every log event the host writes (spec §10 #19 tests search it for secrets).</summary>
    public CapturedLogs Logs { get; } = new();

    /// <summary>Settings applied on top of appsettings; override to add or remove values.</summary>
    protected virtual IDictionary<string, string?> TestSettings => new Dictionary<string, string?>(StringComparer.Ordinal)
    {
        ["Jwt:SigningKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ["Security:IpHashKey"] = Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)),
        ["Bootstrap:AdminSecret"] = BootstrapSecret,
        ["AllowedHosts"] = "*",
        ["FileStorage:RootPath"] = StorageRoot,
        ["AiService:BaseUrl"] = "http://ai-service.test",
        ["AiService:AllowedHosts:0"] = "ai-service.test",
        ["AiService:InboundSecret"] = AiInboundSecret,
        ["AiService:CallbackSecret"] = AiCallbackSecret,
        ["AiService:PreviousCallbackKeyId"] = "ai-0",
        ["AiService:PreviousCallbackSecret"] = AiPreviousCallbackSecret,
        ["AiService:PseudonymPepper"] = Convert.ToHexString(RandomNumberGenerator.GetBytes(32)),
        // Tests drive dispatch and maintenance themselves; the AI service is an in-memory stub.
        ["AiService:BackgroundEnabled"] = "false",
        ["AiService:HttpRetryBaseDelayMilliseconds"] = "0",
        ["Retention:BackgroundEnabled"] = "false",
        ["Notifications:BackgroundEnabled"] = "false",
        // All test requests share one client address; the per-user login throttle (5/min) stays active.
        ["RateLimits:LoginPerIp"] = "10000",
        ["RateLimits:Api"] = "100000",
        ["RateLimits:Ai"] = "10000",
        ["RateLimits:SetupPerHour"] = "10000",
        ["RateLimits:Uploads"] = "10000",
        ["RateLimits:Exports"] = "10000",
        ["RateLimits:ExamViolations"] = "10000",
        ["RateLimits:ExamAnswers"] = "10000",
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
        builder.ConfigureServices(services => services.AddSingleton<ILogEventSink>(Logs));
        foreach (var (key, value) in TestSettings)
        {
            builder.UseSetting(key, value);
        }
    }
}
