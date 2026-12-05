namespace ApecShield.Application.Common.Access;

public enum ModuleAccessDecision
{
    Allowed = 0,

    /// <summary>The caller sees the module but their role lacks the permission (403 <c>MODULE_PERMISSION_DENIED</c>).</summary>
    Forbidden = 1,

    /// <summary>Missing or not visible (404 from the handler; existence is never revealed).</summary>
    NotFound = 2,
}
