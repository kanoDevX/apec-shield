using Microsoft.AspNetCore.DataProtection;

namespace ApecShield.Infrastructure.Identity.Mfa;

/// <summary>
/// Stateless, encrypted, time-limited MFA ticket (cookie <c>as_mfa</c>): user id + security stamp.
/// A password change invalidates outstanding tickets because the stamp changes.
/// </summary>
public sealed class MfaTicketProtector(IDataProtectionProvider provider, TimeProvider time)
{
    private readonly ITimeLimitedDataProtector _protector =
        provider.CreateProtector("ApecShield.MfaTicket.v1").ToTimeLimitedDataProtector();

    public string Protect(Guid userId, string securityStamp, TimeSpan lifetime) =>
        _protector.Protect($"{userId:N}|{securityStamp}", time.GetUtcNow().Add(lifetime));

    public (Guid UserId, string SecurityStamp)? Unprotect(string? ticket)
    {
        if (string.IsNullOrWhiteSpace(ticket) || ticket.Length > 2048)
        {
            return null;
        }

        try
        {
            var payload = _protector.Unprotect(ticket, out var expiration);
            if (expiration < time.GetUtcNow())
            {
                return null;
            }

            var parts = payload.Split('|', 2);
            return parts.Length == 2 && Guid.TryParseExact(parts[0], "N", out var id)
                ? (id, parts[1])
                : null;
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
