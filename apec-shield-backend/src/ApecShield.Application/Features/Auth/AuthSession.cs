using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Auth;

/// <summary>
/// Credentials to place in HttpOnly cookies. Never serialized into a response body.
/// </summary>
public sealed record AuthSession(
    [property: Sensitive] string? AccessToken = null,
    DateTimeOffset? AccessTokenExpiresAt = null,
    [property: Sensitive] string? RefreshToken = null,
    DateTimeOffset? RefreshTokenExpiresAt = null,
    [property: Sensitive] string? MfaTicket = null,
    DateTimeOffset? MfaTicketExpiresAt = null)
{
    public static AuthSession None { get; } = new();
}
