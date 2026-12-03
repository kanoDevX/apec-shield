using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Auth;

public sealed record MfaEnableRequest([property: Sensitive] string Code);
