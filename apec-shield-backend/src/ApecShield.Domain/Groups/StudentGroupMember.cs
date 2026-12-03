namespace ApecShield.Domain.Groups;

/// <summary>Membership of a student in a group.</summary>
public sealed class StudentGroupMember
{
    internal StudentGroupMember(Guid groupId, Guid studentId)
    {
        GroupId = groupId;
        StudentId = studentId;
    }

    public Guid GroupId { get; private set; }

    public Guid StudentId { get; private set; }
}
