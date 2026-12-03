namespace ApecShield.Application.Features.Auth;

/// <summary>The signed-in user as returned by the auth endpoints.</summary>
public sealed record AuthUserDto(Guid Id, string UserName, string FullName, string Role, string PreferredLanguage, bool MfaEnabled);
