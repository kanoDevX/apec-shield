using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Collaborators;

/// <summary>Co-teachers of a module (F15). Listing needs <c>View</c>; changes need <c>ManageCollaborators</c> (owner only).</summary>
public interface IModuleCollaboratorService
{
    Task<Result<IReadOnlyList<CollaboratorDto>>> ListAsync(Guid moduleId, CancellationToken cancellationToken);

    Task<Result<CollaboratorDto>> AddAsync(Guid moduleId, SaveCollaboratorRequest request, CancellationToken cancellationToken);

    Task<Result<CollaboratorDto>> ChangeRoleAsync(Guid moduleId, Guid teacherId, ChangeCollaboratorRoleRequest request,
        CancellationToken cancellationToken);

    Task<Result> RemoveAsync(Guid moduleId, Guid teacherId, CancellationToken cancellationToken);
}
