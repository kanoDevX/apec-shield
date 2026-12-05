using ApecShield.Domain.Common;

namespace ApecShield.Domain.Modules;

/// <summary>A subject container owned by one teacher, with an access list of students.</summary>
public sealed class Module : Entity, IAuditable
{
    private readonly List<ModuleStudent> _students = [];

    private Module()
    {
        SubjectName = string.Empty;
        Code = string.Empty;
    }

    public Guid OwnerTeacherId { get; private set; }

    public string SubjectName { get; private set; }

    public string Code { get; private set; }

    public string? Description { get; private set; }

    public bool IsArchived { get; private set; }

    /// <summary>The semester the module belongs to (F14).</summary>
    public Guid SemesterId { get; private set; }

    /// <summary>The grading scale of the gradebook; <c>null</c> uses the default scale (F11).</summary>
    public Guid? GradingScaleId { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyCollection<ModuleStudent> Students => _students.AsReadOnly();

    public static Module Create(Guid ownerTeacherId, string subjectName, string code, string? description, Guid semesterId)
    {
        return new Module
        {
            OwnerTeacherId = Guard.NotEmpty(ownerTeacherId, "MODULE_OWNER_REQUIRED"),
            SemesterId = Guard.NotEmpty(semesterId, "MODULE_SEMESTER_REQUIRED"),
            SubjectName = Guard.NotBlank(subjectName, "MODULE_SUBJECT_INVALID", DomainLimits.SubjectName),
            Code = Guard.NotBlank(code, "MODULE_CODE_INVALID", DomainLimits.ModuleCode),
            Description = Guard.Optional(description, "MODULE_DESCRIPTION_INVALID", DomainLimits.Description),
        };
    }

    public void UpdateDetails(string subjectName, string code, string? description)
    {
        EnsureActive();
        SubjectName = Guard.NotBlank(subjectName, "MODULE_SUBJECT_INVALID", DomainLimits.SubjectName);
        Code = Guard.NotBlank(code, "MODULE_CODE_INVALID", DomainLimits.ModuleCode);
        Description = Guard.Optional(description, "MODULE_DESCRIPTION_INVALID", DomainLimits.Description);
    }

    /// <summary>Adds a student to the access list. Returns <c>false</c> when already assigned.</summary>
    public bool AssignStudent(Guid studentId, Guid assignedBy, DateTimeOffset now, Guid? sourceGroupId = null)
    {
        EnsureActive();
        Guard.NotEmpty(studentId, "STUDENT_ID_REQUIRED");
        if (_students.Exists(s => s.StudentId == studentId))
        {
            return false;
        }

        _students.Add(new ModuleStudent(Id, studentId, assignedBy, now, sourceGroupId));
        return true;
    }

    public bool UnassignStudent(Guid studentId) => _students.RemoveAll(s => s.StudentId == studentId) > 0;

    public bool HasStudent(Guid studentId) => _students.Exists(s => s.StudentId == studentId);

    /// <summary>Admin-only operation (enforced by the application layer).</summary>
    public void TransferOwnership(Guid newOwnerTeacherId) =>
        OwnerTeacherId = Guard.NotEmpty(newOwnerTeacherId, "MODULE_OWNER_REQUIRED");

    public void MoveToSemester(Guid semesterId)
    {
        EnsureActive();
        SemesterId = Guard.NotEmpty(semesterId, "MODULE_SEMESTER_REQUIRED");
    }

    public void UseGradingScale(Guid? gradingScaleId)
    {
        EnsureActive();
        GradingScaleId = gradingScaleId == Guid.Empty ? null : gradingScaleId;
    }

    public void Archive() => IsArchived = true;

    public void Restore() => IsArchived = false;

    private void EnsureActive() =>
        Guard.That(!IsArchived, "MODULE_ARCHIVED", "The module is archived.", DomainErrorKind.Conflict);
}
