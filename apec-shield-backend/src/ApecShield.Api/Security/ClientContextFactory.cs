using ApecShield.Application.Features.Auth;
using ApecShield.Infrastructure.Security;

namespace ApecShield.Api.Security;

/// <summary>Builds <see cref="ClientContext"/> from the request. The raw IP never leaves this class.</summary>
internal sealed class ClientContextFactory(IClientHasher hasher)
{
    public ClientContext Create(HttpContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        var ipHash = hasher.HashIp(context.Connection.RemoteIpAddress?.ToString());
        return new ClientContext(ipHash, ipHash ?? "unknown");
    }
}
