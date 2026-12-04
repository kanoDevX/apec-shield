using System.Globalization;
using System.Text;
using ApecShield.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai.Signing;

/// <summary>
/// Signs every request to the AI service over the exact bytes that are sent: the content (multipart included)
/// is buffered first and replaced by the buffered copy. Registered inside the resilience handler, so each
/// retry gets a fresh timestamp and nonce (the AI service rejects a replayed nonce).
/// </summary>
internal sealed class HmacSigningHandler(IOptions<AiServiceOptions> options, TimeProvider time) : DelegatingHandler
{
    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var body = Array.Empty<byte>();
        if (request.Content is { } content)
        {
            body = await content.ReadAsByteArrayAsync(cancellationToken);
            if (content is not ByteArrayContent) // multipart and JSON content are streamed: send the buffered bytes
            {
                var buffered = new ByteArrayContent(body);
                foreach (var header in content.Headers)
                {
                    buffered.Headers.TryAddWithoutValidation(header.Key, header.Value);
                }

                request.Content = buffered;
                content.Dispose();
            }
        }

        var timestamp = time.GetUtcNow().ToUnixTimeSeconds();
        var nonce = Guid.NewGuid().ToString();
        var path = request.RequestUri?.AbsolutePath ?? "/";
        var signature = HmacSignature.Compute(Encoding.UTF8.GetBytes(options.Value.InboundSecret), timestamp, nonce,
            request.Method.Method, path, body);

        Set(request, HmacSignature.KeyIdHeader, options.Value.KeyId);
        Set(request, HmacSignature.TimestampHeader, timestamp.ToString(CultureInfo.InvariantCulture));
        Set(request, HmacSignature.NonceHeader, nonce);
        Set(request, HmacSignature.SignatureHeader, signature);
        return await base.SendAsync(request, cancellationToken);
    }

    private static void Set(HttpRequestMessage request, string name, string value)
    {
        request.Headers.Remove(name);
        request.Headers.TryAddWithoutValidation(name, value);
    }
}
