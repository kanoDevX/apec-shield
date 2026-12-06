namespace ApecShield.Api.Endpoints.Platform;

/// <summary>
/// <c>THIRD_PARTY_NOTICES.md</c> of the backend, embedded at build time. CI regenerates it from the CycloneDX SBOMs before
/// the image is built (spec §14 #08, #19).
/// </summary>
internal static class ThirdPartyNotices
{
    public static readonly Lazy<string> Text = new(() =>
    {
        using var stream = typeof(ThirdPartyNotices).Assembly.GetManifestResourceStream("Legal.THIRD_PARTY_NOTICES.md");
        if (stream is null)
        {
            return "# Third-party notices\n\nNot available in this build.\n";
        }

        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    });
}
