using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Auth;

public sealed record LoginRequest(string UserName, [property: Sensitive] string Password);
