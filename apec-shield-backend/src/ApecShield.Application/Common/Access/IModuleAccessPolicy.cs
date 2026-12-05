using ApecShield.Domain.Modules;

namespace ApecShield.Application.Common.Access;

/// <summary>
/// Module permissions of the signed-in teacher (F15): the owner may do everything, collaborators what their role
/// allows (<see cref="ModulePermissions"/>). Every teacher endpoint that addresses a module, test, attempt, appeal or
/// document declares the permission it needs; the API checks it here before the handler runs.
/// </summary>
public interface IModuleAccessPolicy
{
    /// <summary>The caller's role in the module, or <c>null</c> when they have none (or it does not exist).</summary>
    Task<ModuleRole?> RoleAsync(Guid moduleId, CancellationToken cancellationToken);

    Task<bool> CanAsync(Guid moduleId, ModulePermission permission, CancellationToken cancellationToken);

    /// <summary>
    /// Resolves the module of a resource and checks the permission. <see cref="ModuleAccessDecision.NotFound"/> when the
    /// resource does not exist or the caller has no role in its module (the handler then answers 404 as before).
    /// </summary>
    Task<ModuleAccessDecision> CheckAsync(ModuleResource resource, Guid id, ModulePermission permission,
        CancellationToken cancellationToken);
}
