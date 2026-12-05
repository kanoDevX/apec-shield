using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Common.Access;

public static class ModuleAccessErrors
{
    public const string PermissionDeniedCode = "MODULE_PERMISSION_DENIED";

    public static Error PermissionDenied { get; } = Error.Forbidden(PermissionDeniedCode);
}
