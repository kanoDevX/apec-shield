using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Auth;

public sealed record ChangePasswordRequest([property: Sensitive] string CurrentPassword, [property: Sensitive] string NewPassword);
