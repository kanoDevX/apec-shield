using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Net.Http.Headers;

namespace ApecShield.Api.Security;

/// <summary>
/// Caching for the built React SPA (frontend prompt 08 §3): Vite names every file under <c>/assets/</c> after its
/// content hash, so those are cached for a year as immutable; <c>index.html</c> (and every other file, such as the
/// favicon) is revalidated on each load, so a new deployment reaches browsers at once.
/// </summary>
internal static class SpaCaching
{
    public const string Immutable = "public, max-age=31536000, immutable";
    public const string Revalidate = "no-cache";

    public static StaticFileOptions Options() => new() { OnPrepareResponse = Apply };

    public static void Apply(StaticFileResponseContext context)
    {
        var path = context.Context.Request.Path;
        context.Context.Response.Headers[HeaderNames.CacheControl] =
            path.StartsWithSegments("/assets", StringComparison.OrdinalIgnoreCase)
            && !context.File.Name.Equals("index.html", StringComparison.OrdinalIgnoreCase)
                ? Immutable
                : Revalidate;
    }
}
