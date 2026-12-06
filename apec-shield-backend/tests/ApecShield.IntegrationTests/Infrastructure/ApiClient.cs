using System.Net.Http.Json;
using System.Text.Json;
using ApecShield.Application.Features.Compliance;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Net.Http.Headers;

namespace ApecShield.IntegrationTests.Infrastructure;

/// <summary>
/// Browser-like test client over HTTPS: keeps its own cookie jar (so tests can inspect and replay
/// cookies) and sends the CSRF header on every request, like the SPA does. Any response that sets a cookie missing from
/// <see cref="CookieRegistry"/> fails the test (backend prompt 16 §1).
/// </summary>
public sealed class ApiClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly Dictionary<string, string> _cookies = new(StringComparer.Ordinal);

    private ApiClient(HttpClient http) => _http = http;

    public bool SendCsrfHeader { get; set; } = true;

    public IReadOnlyDictionary<string, string> Cookies => _cookies;

    /// <summary>Extra headers sent with every request (e.g. the simulated client address of network tests).</summary>
    public IDictionary<string, string> Headers { get; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public static async Task<ApiClient> CreateAsync(WebApplicationFactory<Program> factory)
    {
        ArgumentNullException.ThrowIfNull(factory);
        var client = new ApiClient(factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = false,
            AllowAutoRedirect = false,
        }));
        using var response = await client.GetAsync("/api/v1/auth/csrf");
        response.EnsureSuccessStatusCode();
        return client;
    }

    public void SetCookie(string name, string value) => _cookies[name] = value;

    public Task<HttpResponseMessage> GetAsync(string url) => SendAsync(new HttpRequestMessage(HttpMethod.Get, url));

    public Task<HttpResponseMessage> PostAsync(string url, object? body = null) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Post, url) { Content = body is null ? null : JsonContent.Create(body) });

    public Task<HttpResponseMessage> PutAsync(string url, object body) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Put, url) { Content = JsonContent.Create(body) });

    public Task<HttpResponseMessage> PatchAsync(string url, object body) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Patch, url) { Content = JsonContent.Create(body) });

    public Task<HttpResponseMessage> PostContentAsync(string url, HttpContent content) =>
        SendAsync(new HttpRequestMessage(HttpMethod.Post, url) { Content = content });

    public async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (_cookies.Count > 0)
        {
            request.Headers.Add(HeaderNames.Cookie, string.Join("; ", _cookies.Select(c => $"{c.Key}={c.Value}")));
        }

        foreach (var (name, value) in Headers)
        {
            request.Headers.Remove(name);
            request.Headers.Add(name, value);
        }

        if (SendCsrfHeader && _cookies.TryGetValue("XSRF-TOKEN", out var csrf))
        {
            request.Headers.Add("X-XSRF-TOKEN", csrf);
        }

        var response = await _http.SendAsync(request);
        var unregistered = CookieRegistry.Unregistered(SetCookieHeaders(response));
        if (unregistered.Count > 0)
        {
            // Spec §14 #04: every cookie the API sets is in the cookie registry (and so in the cookie policy).
            throw new InvalidOperationException(
                $"{request.Method} {request.RequestUri} set unregistered cookie(s): {string.Join(", ", unregistered)}. Add them to CookieRegistry.");
        }

        foreach (var header in SetCookieHeaders(response))
        {
            var cookie = SetCookieHeaderValue.Parse(header);
            var name = cookie.Name.Value!;
            if (string.IsNullOrEmpty(cookie.Value.Value) || cookie.Expires < DateTimeOffset.UtcNow)
            {
                _cookies.Remove(name);
            }
            else
            {
                _cookies[name] = cookie.Value.Value;
            }
        }

        request.Dispose();
        return response;
    }

    public static IEnumerable<string> SetCookieHeaders(HttpResponseMessage response) =>
        response.Headers.TryGetValues(HeaderNames.SetCookie, out var values) ? values : [];

    public static async Task<JsonElement> JsonAsync(HttpResponseMessage response)
    {
        ArgumentNullException.ThrowIfNull(response);
        return await response.Content.ReadFromJsonAsync<JsonElement>();
    }

    public void Dispose() => _http.Dispose();
}
