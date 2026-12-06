using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Notifications;

/// <summary>One-click unsubscribe from e-mail without signing in (spec §14 #18): token-protected and idempotent.</summary>
public interface IEmailUnsubscribeService
{
    /// <summary>Whether the token is valid (for the confirmation page); changes nothing.</summary>
    bool IsValid(string? token);

    /// <summary>Turns e-mail off for the token's event type (or every type). Repeating it is harmless.</summary>
    Task<Result> UnsubscribeAsync(string? token, CancellationToken cancellationToken);
}
