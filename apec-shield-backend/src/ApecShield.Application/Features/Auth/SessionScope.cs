namespace ApecShield.Application.Features.Auth;

/// <summary>What an access token may be used for. Limited scopes carry the <c>scope</c> claim.</summary>
public enum SessionScope
{
    Full = 0,
    PasswordChange = 1,
    MfaEnroll = 2,
}
