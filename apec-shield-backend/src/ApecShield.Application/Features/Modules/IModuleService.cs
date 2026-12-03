using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Modules;

/// <summary>
/// The teacher's modules and their access lists. Every operation is scoped to modules owned by
/// the current teacher; a foreign or missing id is <c>MODULE_NOT_FOUND</c> (404), never 403.
/// </summary>
public interface IModuleService
{
    Task<PagedResult<ModuleDto>> ListAsync(ModuleListQuery query, CancellationToken cancellationToken);

    Task<Result<ModuleDto>> GetAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<ModuleDto>> CreateAsync(SaveModuleRequest request, CancellationToken cancellationToken);

    Task<Result<ModuleDto>> UpdateAsync(Guid id, SaveModuleRequest request, CancellationToken cancellationToken);

    /// <summary>Removes an empty module, or archives one that has tests.</summary>
    Task<Result<ModuleDeletionResponse>> DeleteAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<ModuleDto>> RestoreAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<PagedResult<ModuleStudentDto>>> ListStudentsAsync(Guid id, ModuleStudentQuery query, CancellationToken cancellationToken);

    Task<Result<AssignmentResultDto>> AssignStudentsAsync(Guid id, AssignStudentsRequest request, CancellationToken cancellationToken);

    Task<Result<AssignmentResultDto>> AddGroupAsync(Guid id, GroupAssignmentRequest request, CancellationToken cancellationToken);

    Task<Result<GroupSyncResultDto>> SyncGroupAsync(Guid id, GroupAssignmentRequest request, CancellationToken cancellationToken);

    Task<Result> RemoveStudentAsync(Guid id, Guid studentId, CancellationToken cancellationToken);
}
