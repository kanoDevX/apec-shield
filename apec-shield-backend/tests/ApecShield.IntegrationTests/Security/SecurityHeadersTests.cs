using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.HttpsPolicy;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ApecShield.IntegrationTests.Security;

/// <summary>Backend prompt 08 §2: security headers on every response (spec §10 #02 #18).</summary>
public sealed class SecurityHeadersTests(ApecShieldApiFactory factory) : IClassFixture<ApecShieldApiFactory>
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/health/live")]
    [InlineData("/api/v1/auth/csrf")]
    [InlineData("/api/v1/does-not-exist")]
    [InlineData("/does-not-exist")]
    public async Task EveryResponse_CarriesTheFullHeaderSet_AndNoServerHeaders(string path)
    {
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://apec.test") });

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), Ct);

        Header(response, "Content-Security-Policy").ShouldBe(
            "default-src 'self'; script-src 'self'; style-src 'self'; img-src 'self' blob: data:; font-src 'self'; "
            + "connect-src 'self' wss://apec.test; frame-ancestors 'none'; base-uri 'self'; form-action 'self'; "
            + "object-src 'none'; upgrade-insecure-requests");
        Header(response, "X-Content-Type-Options").ShouldBe("nosniff");
        Header(response, "Referrer-Policy").ShouldBe("no-referrer");
        Header(response, "Permissions-Policy").ShouldBe("camera=(), microphone=(), geolocation=(), payment=(), usb=()");
        Header(response, "Cross-Origin-Opener-Policy").ShouldBe("same-origin");
        Header(response, "Cross-Origin-Resource-Policy").ShouldBe("same-origin");
        Header(response, "X-Frame-Options").ShouldBe("DENY");
        Header(response, "Strict-Transport-Security").ShouldBe("max-age=31536000; includeSubDomains");
        foreach (var leaked in new[] { "Server", "X-Powered-By", "X-AspNet-Version", "SourceMap", "X-SourceMap" })
        {
            Header(response, leaked).ShouldBeNull(leaked);
        }
    }

    [Fact]
    public async Task ApiResponses_AreNeverCached()
    {
        using var client = factory.CreateClient(new() { BaseAddress = new Uri("https://apec.test") });

        using var response = await client.GetAsync(new Uri("/api/v1/auth/csrf", UriKind.Relative), Ct);

        response.IsSuccessStatusCode.ShouldBeTrue();
        response.Headers.CacheControl!.NoStore.ShouldBeTrue();
    }

    [Fact]
    public void Hsts_IsOneYearWithSubdomains()
    {
        var hsts = factory.Services.GetRequiredService<IOptions<HstsOptions>>().Value;

        hsts.MaxAge.ShouldBe(TimeSpan.FromDays(365));
        hsts.IncludeSubDomains.ShouldBeTrue();
    }

    private static string? Header(HttpResponseMessage response, string name) =>
        response.Headers.TryGetValues(name, out var values) || response.Content.Headers.TryGetValues(name, out values)
            ? string.Join(", ", values)
            : null;
}
