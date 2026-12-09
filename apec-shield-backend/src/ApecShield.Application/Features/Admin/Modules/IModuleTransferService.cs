using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Admin.Modules;

public interface IModuleTransferService
{
    /// <summary>Every module of the college with its owner (archived ones on request).</summary>
    Task<PagedResult<AdminModuleDto>> ListAsync(AdminModuleListQuery query, CancellationToken cancellationToken);

    Task<Result> TransferAsync(Guid moduleId, TransferModuleRequest request, CancellationToken cancellationToken);
}
