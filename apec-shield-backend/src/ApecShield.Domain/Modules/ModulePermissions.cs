namespace ApecShield.Domain.Modules;

/// <summary>
/// The permission matrix of F15. The owner may do everything; collaborators get what their role allows.
/// <code>
///                       Owner Editor Grader Viewer
/// View                    ✓     ✓      ✓      ✓
/// ViewResults             ✓     ✓      ✓      ✓
/// EditContent             ✓     ✓
/// Monitor                 ✓     ✓
/// Grade                   ✓            ✓
/// ManageModule            ✓
/// ManageCollaborators     ✓
/// </code>
/// </summary>
public static class ModulePermissions
{
    private static readonly IReadOnlyList<ModuleRole> AllCollaborators = [ModuleRole.Editor, ModuleRole.Grader, ModuleRole.Viewer];
    private static readonly IReadOnlyList<ModuleRole> Editors = [ModuleRole.Editor];
    private static readonly IReadOnlyList<ModuleRole> Graders = [ModuleRole.Grader];
    private static readonly IReadOnlyList<ModuleRole> Nobody = [];

    public static bool Allows(ModuleRole role, ModulePermission permission) =>
        role == ModuleRole.Owner || CollaboratorRolesWith(permission).Contains(role);

    /// <summary>The collaborator roles that have a permission (the owner always has it).</summary>
    public static IReadOnlyList<ModuleRole> CollaboratorRolesWith(ModulePermission permission) => permission switch
    {
        ModulePermission.View or ModulePermission.ViewResults => AllCollaborators,
        ModulePermission.EditContent or ModulePermission.Monitor => Editors,
        ModulePermission.Grade => Graders,
        ModulePermission.ManageModule or ModulePermission.ManageCollaborators => Nobody,
        _ => throw new ArgumentOutOfRangeException(nameof(permission), permission, "Unknown module permission."),
    };
}
