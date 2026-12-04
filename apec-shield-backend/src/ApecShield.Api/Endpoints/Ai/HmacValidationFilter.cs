using System.Globalization;
using System.Net;
using System.Text;
using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Features.Ai;
using ApecShield.Infrastructure.Ai.Signing;
using ApecShield.Infrastructure.Options;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;

namespace ApecShield.Api.Endpoints.Ai;

/// <summary>
/// Authenticates AI service callbacks (spec §12.1, webhook #17). In order: optional source-network allow-list,
/// body ≤ 2 MB (read once and kept for the handler), known key id, timestamp within ±300 s, signature over the exact
/// bytes (constant-time compare; during a rotation the previous key id and secret are accepted too), and a nonce not seen in the last 10 minutes (recorded only after the signature
/// matched). Every authentication failure answers the same <c>401 AI_SIGNATURE_INVALID</c>; the reason is logged.
/// </summary>
internal sealed partial class HmacValidationFilter(
    IOptions<AiServiceOptions> options,
    IMemoryCache cache,
    TimeProvider time,
    ILogger<HmacValidationFilter> logger) : IEndpointFilter
{
    public const long MaxBodyBytes = 2 * 1024 * 1024;
    public static readonly TimeSpan NonceLifetime = TimeSpan.FromMinutes(10);
    private const string BodyKey = "ai-callback-body";
    private static readonly Lock NonceLock = new();

    /// <summary>The verified body bytes, for the endpoint handler.</summary>
    public static ReadOnlyMemory<byte> VerifiedBody(HttpContext http)
    {
        ArgumentNullException.ThrowIfNull(http);
        return http.Items[BodyKey] as byte[] ?? throw new InvalidOperationException("The callback body was not verified.");
    }

    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var http = context.HttpContext;
        if (!FromAllowedNetwork(http.Connection.RemoteIpAddress))
        {
            LogRejected(logger, "network");
            return Problem(StatusCodes.Status403Forbidden, "CALLBACK_NETWORK_DENIED");
        }

        if (http.Features.Get<IHttpMaxRequestBodySizeFeature>() is { IsReadOnly: false } sizeFeature)
        {
            sizeFeature.MaxRequestBodySize = MaxBodyBytes;
        }

        if (http.Request.ContentLength > MaxBodyBytes)
        {
            return Problem(StatusCodes.Status413PayloadTooLarge, "PAYLOAD_TOO_LARGE");
        }

        var body = await ReadBodyAsync(http.Request, http.RequestAborted);
        if (body is null)
        {
            return Problem(StatusCodes.Status413PayloadTooLarge, "PAYLOAD_TOO_LARGE");
        }

        if (Verify(http.Request, body) is { } reason)
        {
            LogRejected(logger, reason);
            return Problem(StatusCodes.Status401Unauthorized, AiErrors.SignatureInvalid);
        }

        http.Items[BodyKey] = body;
        return await next(context);
    }

    /// <returns>Why the request is rejected, or <c>null</c> when it is authentic and fresh.</returns>
    private string? Verify(HttpRequest request, byte[] body)
    {
        var headers = request.Headers;
        if (SecretFor(headers[HmacSignature.KeyIdHeader].ToString()) is not { } secret)
        {
            return "key id";
        }

        if (!long.TryParse(headers[HmacSignature.TimestampHeader], NumberStyles.None, CultureInfo.InvariantCulture, out var timestamp)
            || Math.Abs(time.GetUtcNow().ToUnixTimeSeconds() - timestamp) > HmacSignature.MaxClockSkew.TotalSeconds)
        {
            return "timestamp";
        }

        var nonce = headers[HmacSignature.NonceHeader].ToString();
        if (!Guid.TryParseExact(nonce, "D", out _))
        {
            return "nonce format";
        }

        var expected = HmacSignature.Compute(Encoding.UTF8.GetBytes(secret), timestamp, nonce,
            request.Method, request.Path.Value ?? string.Empty, body);
        if (!HmacSignature.Matches(expected, headers[HmacSignature.SignatureHeader]))
        {
            return "signature";
        }

        return TryRecordNonce(nonce) ? null : "replayed nonce";
    }

    /// <summary>The callback secret of a key id: the current one, or the previous one during a rotation window.</summary>
    private string? SecretFor(string keyId)
    {
        var settings = options.Value;
        if (string.Equals(keyId, settings.CallbackKeyId, StringComparison.Ordinal))
        {
            return settings.CallbackSecret;
        }

        return !string.IsNullOrEmpty(settings.PreviousCallbackKeyId)
               && string.Equals(keyId, settings.PreviousCallbackKeyId, StringComparison.Ordinal)
            ? settings.PreviousCallbackSecret
            : null;
    }

    private bool TryRecordNonce(string nonce)
    {
        var key = "ai-callback-nonce:" + nonce.ToLowerInvariant();
        lock (NonceLock)
        {
            if (cache.TryGetValue(key, out _))
            {
                return false;
            }

            cache.Set(key, true, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = NonceLifetime, Size = 1 });
            return true;
        }
    }

    private bool FromAllowedNetwork(IPAddress? address)
    {
        var networks = options.Value.CallbackAllowedNetworks;
        if (networks.Length == 0)
        {
            return true;
        }

        if (address is null)
        {
            return false;
        }

        var candidate = address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;
        return networks.Any(n => IPNetwork.Parse(n).Contains(candidate));
    }

    private static async Task<byte[]?> ReadBodyAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await request.Body.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBodyBytes)
            {
                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }

    private static ProblemHttpResult Problem(int status, string code) =>
        TypedResults.Problem(statusCode: status, extensions: new Dictionary<string, object?>(StringComparer.Ordinal)
        {
            [ProblemDetailsSetup.CodeKey] = code,
        });

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI callback rejected ({Reason})")]
    private static partial void LogRejected(ILogger logger, string reason);
}
