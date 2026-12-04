using System.Net;
using ApecShield.IntegrationTests.Infrastructure;
using Microsoft.AspNetCore.Hosting;

namespace ApecShield.IntegrationTests.Security;

/// <summary>Backend prompt 08 §8 / spec §10 #18: a source map that slips into wwwroot is never served.</summary>
public sealed class SourceMapTests : IDisposable
{
    private readonly string _webRoot = Path.Combine(Path.GetTempPath(), "apec-shield-tests", "wwwroot-" + Guid.NewGuid().ToString("N"));

    public SourceMapTests()
    {
        Directory.CreateDirectory(Path.Combine(_webRoot, "assets"));
        File.WriteAllText(Path.Combine(_webRoot, "assets", "app.js"), "console.log('app');\n");
        File.WriteAllText(Path.Combine(_webRoot, "assets", "app.js.map"), "{\"version\":3,\"sources\":[\"src/secret.tsx\"]}");
    }

    [Theory]
    [InlineData("/assets/app.js.map")]
    [InlineData("/assets/APP.JS.MAP")]
    [InlineData("/assets/missing.css.map")]
    public async Task SourceMaps_Return404_WhileTheBundleIsServed(string mapPath)
    {
        using var factory = new WebRootFactory(_webRoot);
        using var client = factory.CreateClient();
        var ct = TestContext.Current.CancellationToken;

        using (var bundle = await client.GetAsync(new Uri("/assets/app.js", UriKind.Relative), ct))
        {
            bundle.StatusCode.ShouldBe(HttpStatusCode.OK);
            bundle.Headers.Contains("SourceMap").ShouldBeFalse();
            bundle.Headers.Contains("X-SourceMap").ShouldBeFalse();
        }

        using var map = await client.GetAsync(new Uri(mapPath, UriKind.Relative), ct);
        map.StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await map.Content.ReadAsStringAsync(ct)).ShouldNotContain("secret.tsx");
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
