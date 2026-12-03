using ApecShield.Application.Common.Logging;

namespace ApecShield.Application.Features.Admin.Users;

public sealed record ResetPasswordResponse([property: Sensitive] string TemporaryPassword);
