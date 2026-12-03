namespace ApecShield.Application.Features.Modules;

/// <summary>Read-only student and group lists that teachers use to build access lists.</summary>
public interface IStudentDirectory
{
    Task<IReadOnlyList<StudentLookupDto>> LookupAsync(string? search, Guid? groupId, CancellationToken cancellationToken);

    Task<IReadOnlyList<TeacherGroupDto>> GroupsAsync(CancellationToken cancellationToken);
}
