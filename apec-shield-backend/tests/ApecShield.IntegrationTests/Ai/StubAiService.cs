using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Security.Cryptography;
using System.Text;

namespace ApecShield.IntegrationTests.Ai;

/// <summary>
/// In-memory stand-in for the Python AI service (primary handler of the API's typed client). It verifies the request
/// signature with its own implementation of spec §12.1, records every request and answers <see cref="ResponseStatus"/>.
/// </summary>
public sealed class StubAiService(Func<string> inboundSecret) : HttpMessageHandler
{
    private readonly ConcurrentQueue<StubAiRequest> _requests = new();

    public HttpStatusCode ResponseStatus { get; set; } = HttpStatusCode.Accepted;

    public IReadOnlyList<StubAiRequest> Requests => _requests.ToList();

    public void Reset()
    {
        _requests.Clear();
        ResponseStatus = HttpStatusCode.Accepted;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        var valid = Verify(request, body);
        _requests.Enqueue(new StubAiRequest(request.Method.Method, request.RequestUri!.AbsolutePath,
            request.Content?.Headers.ContentType?.ToString(), body, valid));
        if (!valid)
        {
            return new HttpResponseMessage(HttpStatusCode.Unauthorized);
        }

        return request.Method == HttpMethod.Get
            ? new HttpResponseMessage(HttpStatusCode.NotFound)
            : new HttpResponseMessage(ResponseStatus) { Content = new StringContent("{}", Encoding.UTF8, "application/json") };
    }

    private bool Verify(HttpRequestMessage request, byte[] body)
    {
        string Header(string name) => request.Headers.TryGetValues(name, out var values) ? values.Single() : string.Empty;

        var timestamp = Header("X-AS-Timestamp");
        var nonce = Header("X-AS-Nonce");
        var canonical = string.Join('.', timestamp, nonce, request.Method.Method, request.RequestUri!.AbsolutePath,
            Convert.ToHexStringLower(SHA256.HashData(body)));
        var expected = "v1=" + Convert.ToHexStringLower(
            HMACSHA256.HashData(Encoding.UTF8.GetBytes(inboundSecret()), Encoding.UTF8.GetBytes(canonical)));
        return string.Equals(Header("X-AS-KeyId"), "api-1", StringComparison.Ordinal)
            && long.TryParse(timestamp, NumberStyles.None, CultureInfo.InvariantCulture, out _)
            && Guid.TryParse(nonce, out _)
            && string.Equals(Header("X-AS-Signature"), expected, StringComparison.Ordinal);
    }
}
