using ApecShield.Domain.Common;

namespace ApecShield.Domain.Groups;

/// <summary>An academic group such as <c>NGD-23-1</c>. A student belongs to at most one active group.</summary>
public sealed class StudentGroup : Entity, IAuditable
{
    private readonly List<StudentGroupMember> _members = [];

    private StudentGroup()
    {
        Name = string.Empty;
    }

    public string Name { get; private set; }

    public int AdmissionYear { get; private set; }

    public bool IsArchived { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public IReadOnlyCollection<StudentGroupMember> Members => _members.AsReadOnly();

    public static StudentGroup Create(string name, int admissionYear)
    {
        Guard.That(admissionYear is >= 2000 and <= 2100, "GROUP_ADMISSION_YEAR_INVALID");
        return new StudentGroup
        {
            Name = Guard.NotBlank(name, "GROUP_NAME_INVALID", DomainLimits.GroupName),
            AdmissionYear = admissionYear,
        };
    }

    public void Rename(string name)
    {
        EnsureActive();
        Name = Guard.NotBlank(name, "GROUP_NAME_INVALID", DomainLimits.GroupName);
    }

    public void AddMember(Guid studentId)
    {
        EnsureActive();
        Guard.NotEmpty(studentId, "STUDENT_ID_REQUIRED");
        if (_members.Exists(m => m.StudentId == studentId))
        {
            return;
        }

        _members.Add(new StudentGroupMember(Id, studentId));
    }

    public void RemoveMember(Guid studentId) => _members.RemoveAll(m => m.StudentId == studentId);

    /// <summary>Archives the group and releases its members so they can join a new group.</summary>
    public void Archive()
    {
        IsArchived = true;
        _members.Clear();
    }

    private void EnsureActive() =>
        Guard.That(!IsArchived, "GROUP_ARCHIVED", "The group is archived.", DomainErrorKind.Conflict);
}
