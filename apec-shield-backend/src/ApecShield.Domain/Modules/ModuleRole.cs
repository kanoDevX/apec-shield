namespace ApecShield.Domain.Modules;

/// <summary>What a teacher is to a module (F15): its owner or a collaborator with one of three roles.</summary>
public enum ModuleRole
{
    Owner = 0,

    /// <summary>Edits tests and questions, monitors exams and restores access.</summary>
    Editor = 1,

    /// <summary>Grades essays, sees results and resolves appeals.</summary>
    Grader = 2,

    /// <summary>Read-only.</summary>
    Viewer = 3,
}
