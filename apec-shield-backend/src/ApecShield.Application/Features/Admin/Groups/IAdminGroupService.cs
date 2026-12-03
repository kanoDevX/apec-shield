using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Admin.Groups;

/// <summary>Student groups (Admin writes; teachers read via their own endpoints).</summary>
public interface IAdminGroupService
{
    Task<IReadOnlyList<GroupDto>> ListAsync(bool includeArchived, CancellationToken cancellationToken);

    Task<Result<GroupDetailsDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<GroupDto>> CreateAsync(SaveGroupRequest request, CancellationToken cancellationToken);

    Task<Result<GroupDto>> UpdateAsync(Guid id, SaveGroupRequest request, CancellationToken cancellationToken);

    Task<Result> ArchiveAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Adds students; a student already in another group is moved.</summary>
    Task<Result<GroupDto>> AddMembersAsync(Guid id, GroupMembersRequest request, CancellationToken cancellationToken);

    Task<Result<GroupDto>> RemoveMembersAsync(Guid id, GroupMembersRequest request, CancellationToken cancellationToken);
}
