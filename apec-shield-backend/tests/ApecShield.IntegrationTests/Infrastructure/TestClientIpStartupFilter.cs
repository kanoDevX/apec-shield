using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;

namespace ApecShield.IntegrationTests.Infrastructure;

/// <summary>
/// The in-memory test server has no TCP peer, so <c>RemoteIpAddress</c> is null. This filter runs before the app's
/// pipeline (and so before the forwarded-headers middleware) and sets the peer address from
/// <see cref="Header"/>, which lets tests act as a direct client, an untrusted host or the trusted proxy.
/// </summary>
public sealed class TestClientIpStartupFilter : IStartupFilter
{
    public const string Header = "X-Test-Client-Ip";

    /// <summary>The only proxy the test host trusts (<c>ForwardedHeaders:KnownProxies</c>), from TEST-NET-1.</summary>
    public const string TrustedProxy = "192.0.2.10";

    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.Use((context, nextMiddleware) =>
        {
            if (context.Request.Headers.TryGetValue(Header, out var value) && IPAddress.TryParse(value.ToString(), out var address))
            {
                context.Connection.RemoteIpAddress = address;
                context.Request.Headers.Remove(Header);
            }

            return nextMiddleware(context);
        });
        next(app);
    };
}
