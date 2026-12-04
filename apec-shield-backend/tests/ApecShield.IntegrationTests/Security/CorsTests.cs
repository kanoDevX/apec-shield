using System.Net;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace ApecShield.IntegrationTests.Security;

/// <summary>Backend prompt 08 §4 / spec §10 #16: no CORS outside Development; an exact allowlist in Development.</summary>
public sealed class CorsTests
{
    private const string Evil = "https://evil.example";
    private const string DevSpa = "https://localhost:5173";

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/api/v1/auth/csrf")]
    [InlineData("/hubs/exam/negotiate")]
    public async Task NonDevelopmentHost_SendsNoCorsHeaders_EvenForItsOwnDevOrigin(string path)
    {
        using var factory = new ApecShieldApiFactory();
        using var client = factory.CreateClient();

        foreach (var origin in new[] { Evil, DevSpa })
        {
            using var preflight = await client.SendAsync(Preflight(path, origin), Ct);
            using var simple = await client.SendAsync(Get(path, origin), Ct);

            AllowedOrigin(preflight).ShouldBeNull();
            AllowedOrigin(simple).ShouldBeNull();
        }
    }

    [Fact]
    public async Task DevelopmentHost_AllowsOnlyTheExactSpaOrigin_WithCredentials()
    {
        using var factory = new DevelopmentFactory();
        using var client = factory.CreateClient();

        using (var allowed = await client.SendAsync(Preflight("/api/v1/auth/login", DevSpa), Ct))
        {
            allowed.StatusCode.ShouldBe(HttpStatusCode.NoContent);
            AllowedOrigin(allowed).ShouldBe(DevSpa);
            allowed.Headers.GetValues("Access-Control-Allow-Credentials").Single().ShouldBe("true");
        }

        foreach (var origin in new[] { Evil, "https://localhost:5174", "http://localhost:5173", "null" })
        {
            using var denied = await client.SendAsync(Preflight("/api/v1/auth/login", origin), Ct);
            using var simple = await client.SendAsync(Get("/api/v1/auth/csrf", origin), Ct);
            AllowedOrigin(denied).ShouldBeNull(origin);
            AllowedOrigin(simple).ShouldBeNull(origin);
        }
    }

    private static HttpRequestMessage Preflight(string path, string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Options, path);
        request.Headers.Add("Origin", origin);
        request.Headers.Add("Access-Control-Request-Method", "POST");
        request.Headers.Add("Access-Control-Request-Headers", "content-type,x-xsrf-token");
        return request;
    }

    private static HttpRequestMessage Get(string path, string origin)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("Origin", origin);
        return request;
    }

    private static string? AllowedOrigin(HttpResponseMessage response) =>
        response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) ? values.Single() : null;

    /// <summary>The real Development configuration (no database start-up work).</summary>
    private sealed class DevelopmentFactory : ApecShieldApiFactory
    {
        protected override IDictionary<string, string?> TestSettings
        {
            get
            {
                var settings = base.TestSettings;
                settings["Seed:MigrateOnStartup"] = "false";
                settings["Seed:DemoData"] = "false";
                return settings;
            }
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseEnvironment("Development");
        }
    }
}
