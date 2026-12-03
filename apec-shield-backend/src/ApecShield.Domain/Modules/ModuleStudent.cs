namespace ApecShield.Domain.Modules;

/// <summary>Access-list entry: a student may take the tests of this module.</summary>
public sealed class ModuleStudent
{
    internal ModuleStudent(Guid moduleId, Guid studentId, Guid assignedBy, DateTimeOffset assignedAt, Guid? sourceGroupId)
    {
        ModuleId = moduleId;
        StudentId = studentId;
        AssignedBy = assignedBy;
        AssignedAt = assignedAt;
        SourceGroupId = sourceGroupId;
    }

    public Guid ModuleId { get; private set; }

    public Guid StudentId { get; private set; }

    public DateTimeOffset AssignedAt { get; private set; }

    public Guid AssignedBy { get; private set; }

    /// <summary>Set when the student was added as part of a group snapshot.</summary>
    public Guid? SourceGroupId { get; private set; }
}
