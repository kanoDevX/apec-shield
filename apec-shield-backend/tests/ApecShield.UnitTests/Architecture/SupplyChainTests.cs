using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace ApecShield.UnitTests.Architecture;

/// <summary>
/// Spec §10 #05 #18 #20: outbound HTTP only through the AI client, locked and reviewed dependencies,
/// no debug symbols in Release builds.
/// </summary>
public sealed partial class SupplyChainTests
{
    private static readonly string Root = FindRepositoryRoot();

    /// <summary>The only socket outside the AI client: the container HEALTHCHECK probe of its own loopback port.</summary>
    private static readonly string LoopbackHealthProbe = Path.Combine("ApecShield.Api", "Health", "HealthProbe.cs");

    /// <summary>Packages whose current versions are commercially licensed (spec §10 #20).</summary>
    private static readonly string[] Forbidden = ["MediatR", "AutoMapper", "MassTransit", "FluentAssertions", "Moq"];

    [Fact]
    public void EveryProject_HasACommittedLockFile_AndLockedRestoreIsOn()
    {
        var projects = Directory.EnumerateFiles(Root, "*.csproj", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .ToList();

        projects.Count.ShouldBeGreaterThanOrEqualTo(6);
        projects.Where(p => !File.Exists(Path.Combine(Path.GetDirectoryName(p)!, "packages.lock.json")))
            .Select(p => Path.GetRelativePath(Root, p)).ShouldBeEmpty();

        var props = XDocument.Load(Path.Combine(Root, "Directory.Build.props"));
        Value(props, "RestorePackagesWithLockFile").ShouldBe("true");
        props.Descendants("PropertyGroup")
            .Where(g => (g.Attribute("Condition")?.Value ?? string.Empty).Contains("Release", StringComparison.Ordinal))
            .Select(g => g.Element("DebugType")?.Value).ShouldContain("none");
    }

    [Fact]
    public void NoCommerciallyLicensedPackages_AreReferenced()
    {
        var packages = XDocument.Load(Path.Combine(Root, "Directory.Packages.props")).Descendants("PackageVersion")
            .Select(p => p.Attribute("Include")!.Value)
            .ToList();

        packages.ShouldNotBeEmpty();
        packages.Where(p => Forbidden.Any(f => p.StartsWith(f, StringComparison.OrdinalIgnoreCase))).ShouldBeEmpty();
    }

    /// <summary>PDFsharp-MigraDoc 6.5.0 and later are AGPL-3.0-only with a runtime license check; 6.2.x is the last MIT line.</summary>
    [Fact]
    public void PdfSharp_StaysOnTheMitLicensedLine()
    {
        var version = XDocument.Load(Path.Combine(Root, "Directory.Packages.props")).Descendants("PackageVersion")
            .Single(p => string.Equals(p.Attribute("Include")!.Value, "PDFsharp-MigraDoc", StringComparison.Ordinal))
            .Attribute("Version")!.Value;

        Version.Parse(version).ShouldBeLessThan(new Version(6, 5), "upgrading needs a license decision (AGPL or commercial)");
    }

    [Fact]
    public void OutboundHttp_IsOnlyMadeByTheAiServiceClient()
    {
        var src = Path.Combine(Root, "src");
        var offenders = Directory.EnumerateFiles(src, "*.cs", SearchOption.AllDirectories)
            .Where(p => !p.Contains($"{Path.DirectorySeparatorChar}obj{Path.DirectorySeparatorChar}", StringComparison.Ordinal))
            .Where(p => !Path.GetRelativePath(src, p).StartsWith(Path.Combine("ApecShield.Infrastructure", "Ai"), StringComparison.Ordinal))
            .Where(p => !string.Equals(Path.GetRelativePath(src, p), LoopbackHealthProbe, StringComparison.Ordinal))
            .Where(p => OutboundApi().IsMatch(File.ReadAllText(p)))
            .Select(p => Path.GetRelativePath(src, p))
            .ToList();

        offenders.ShouldBeEmpty("user-supplied URLs are never fetched (SSRF, spec §10 #05)");
    }

    /// <summary>The container HEALTHCHECK may open a socket, but only to the fixed loopback address.</summary>
    [Fact]
    public void HealthProbe_ConnectsOnlyToLoopback()
    {
        var probe = File.ReadAllText(Path.Combine(Root, "src", LoopbackHealthProbe));
        probe.ShouldContain("ConnectAsync(IPAddress.Loopback, port");
        Regex.Count(probe, @"ConnectAsync\(", RegexOptions.None, TimeSpan.FromSeconds(1)).ShouldBe(1);
        probe.ShouldNotContain("HttpClient");
    }

    private static string? Value(XDocument document, string name) => document.Descendants(name).FirstOrDefault()?.Value;

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "apec-shield-backend.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    [GeneratedRegex(@"\b(HttpClient|IHttpClientFactory|WebRequest|WebClient|TcpClient|Socket|HttpMessageInvoker)\b", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex OutboundApi();
}
