namespace ApecShield.Application.Features.Auth;

/// <summary>Result of a login step: the public response plus the cookies the API must set.</summary>
public sealed record AuthOutcome(LoginResponse Response, AuthSession Session);
