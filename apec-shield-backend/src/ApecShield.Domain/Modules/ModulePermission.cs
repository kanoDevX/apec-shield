namespace ApecShield.Domain.Modules;

/// <summary>Actions on a module and everything inside it (F15). See <see cref="ModulePermissions"/> for who may do what.</summary>
[System.Diagnostics.CodeAnalysis.SuppressMessage("Naming", "CA1711:Identifiers should not have incorrect suffix",
    Justification = "Name from the F15 specification (IModuleAccessPolicy.Can(user, module, Permission)).")]
public enum ModulePermission
{
    /// <summary>See the module, its students, tests and questions.</summary>
    View = 0,

    /// <summary>See attempts, results, statistics, the gradebook and integrity reports; export and print documents.</summary>
    ViewResults = 1,

    /// <summary>Create and change tests, questions, draw rules, overrides and networks.</summary>
    EditContent = 2,

    /// <summary>Run classroom sessions, watch the live monitor, restore, end or extend attempts, request AI analysis, set the integrity verdict.</summary>
    Monitor = 3,

    /// <summary>Grade essays, regrade, resolve appeals, configure the gradebook, adjust and publish grades.</summary>
    Grade = 4,

    /// <summary>Change the module itself: details, students, semester, grading scale, delete and restore.</summary>
    ManageModule = 5,

    /// <summary>Add, change and remove collaborators.</summary>
    ManageCollaborators = 6,
}
