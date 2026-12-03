using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Auth;

/// <summary>Recovery codes, shown exactly once (only hashes are stored).</summary>
public sealed record MfaEnableResponse([property: Sensitive] IReadOnlyList<string> RecoveryCodes, AuthUserDto User);
