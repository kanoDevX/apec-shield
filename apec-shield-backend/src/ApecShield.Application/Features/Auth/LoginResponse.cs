namespace ApecShield.Application.Features.Auth;

/// <summary>Body of login-type responses. Tokens travel only in cookies.</summary>
public sealed record LoginResponse(LoginStatus Status, AuthUserDto? User = null);
