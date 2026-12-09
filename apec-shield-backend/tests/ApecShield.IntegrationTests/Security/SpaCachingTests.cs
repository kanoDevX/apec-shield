using System.Net;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace ApecShield.IntegrationTests.Security;

/// <summary>Frontend prompt 08 §3: hashed assets are cached for a year, index.html is revalidated on every load.</summary>
public sealed class SpaCachingTests : IDisposable
{
    private readonly string _webRoot = Path.Combine(Path.GetTempPath(), "apec-shield-tests", "spa-" + Guid.NewGuid().ToString("N"));

    public SpaCachingTests()
    {
        Directory.CreateDirectory(Path.Combine(_webRoot, "assets"));
        File.WriteAllText(Path.Combine(_webRoot, "index.html"), "<!doctype html><div id=\"root\"></div>");
        File.WriteAllText(Path.Combine(_webRoot, "assets", "index-AbC123xY.js"), "console.log('app');\n");
        File.WriteAllText(Path.Combine(_webRoot, "favicon.svg"), "<svg xmlns=\"http://www.w3.org/2000/svg\"/>");
    }

    [Theory]
    [InlineData("/assets/index-AbC123xY.js", "public, max-age=31536000, immutable")]
    [InlineData("/favicon.svg", "no-cache")]
    [InlineData("/index.html", "no-cache")]
    [InlineData("/student/tests/1", "no-cache")]
    public async Task CacheControl_FollowsTheFileKind(string path, string expected)
    {
        using var factory = new WebRootFactory(_webRoot);
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        using var response = await client.GetAsync(new Uri(path, UriKind.Relative), ct);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        response.Headers.CacheControl?.ToString().ShouldBe(expected);
    }

    public void Dispose() => Directory.Delete(_webRoot, recursive: true);

    private sealed class WebRootFactory(string webRoot) : ApecShieldApiFactory
    {
        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            base.ConfigureWebHost(builder);
            builder.UseWebRoot(webRoot);
        }
    }
}
