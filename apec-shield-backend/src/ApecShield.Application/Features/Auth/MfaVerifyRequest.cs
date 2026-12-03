using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Auth;

/// <summary>Either a 6-digit authenticator code or a one-time recovery code.</summary>
public sealed record MfaVerifyRequest([property: Sensitive] string? Code, [property: Sensitive] string? RecoveryCode);
