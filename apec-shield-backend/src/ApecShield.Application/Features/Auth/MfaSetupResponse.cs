using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Auth;

/// <summary>Authenticator key for enrollment; the SPA renders the QR code locally from <see cref="OtpauthUri"/>.</summary>
public sealed record MfaSetupResponse([property: Sensitive] string SharedKey, [property: Sensitive] string OtpauthUri);
