using System.Net;
using System.Text.Json;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.Extensions.Options;

namespace ApecShield.IntegrationTests.Platform;

public sealed class PlatformTests(ApecShieldApiFactory factory) : IClassFixture<ApecShieldApiFactory>
{
    [Fact]
    public async Task HealthLive_Returns200()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    [Fact]
    public async Task UnknownApiRoute_Returns404ProblemWithCodeAndTraceId()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/api/v1/does-not-exist", UriKind.Relative), TestContext.Current.CancellationToken);

        response.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        response.Content.Headers.ContentType?.MediaType.ShouldBe("application/problem+json");

        using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync(TestContext.Current.CancellationToken));
        body.RootElement.GetProperty("code").GetString().ShouldBe("NOT_FOUND");
        body.RootElement.GetProperty("traceId").GetString().ShouldNotBeNullOrWhiteSpace();
    }

    [Fact]
    public async Task Responses_CarryBaselineSecurityHeaders_AndNoServerHeader()
    {
        using var client = factory.CreateClient();

        using var response = await client.GetAsync(new Uri("/health/live", UriKind.Relative), TestContext.Current.CancellationToken);

        response.Headers.GetValues("X-Content-Type-Options").Single().ShouldBe("nosniff");
        response.Headers.GetValues("X-Frame-Options").Single().ShouldBe("DENY");
        response.Headers.Contains("Server").ShouldBeFalse();
    }

    [Fact]
    public void Startup_FailsWhenJwtKeyIsMissing()
    {
        using var broken = new FactoryWithoutJwtKey();

        var exception = Should.Throw<OptionsValidationException>(() => broken.CreateClient());

        exception.Message.ShouldContain("Jwt:SigningKey");
    }

    [Fact]
    public void Startup_FailsWhenJwtKeyIsTooShort()
    {
        using var broken = new FactoryWithShortJwtKey();

        Should.Throw<OptionsValidationException>(() => broken.CreateClient());
    }

    [Fact]
    public void Startup_FailsWhenConnectionStringIsMissing()
    {
        using var broken = new FactoryWith("ConnectionStrings:ApecShield", string.Empty);

        Should.Throw<InvalidOperationException>(() => broken.CreateClient()).Message.ShouldContain("ConnectionStrings:ApecShield");
    }

    private sealed class FactoryWithoutJwtKey() : FactoryWith("Jwt:SigningKey", string.Empty);

    private sealed class FactoryWithShortJwtKey() : FactoryWith("Jwt:SigningKey", Convert.ToBase64String(new byte[8]));

    /// <summary>Valid test settings with one value replaced.</summary>
    private class FactoryWith(string key, string? value) : ApecShieldApiFactory
    {
        protected override IDictionary<string, string?> TestSettings
        {
            get
            {
                var settings = base.TestSettings;
                settings[key] = value;
                return settings;
            }
        }
    }
}
