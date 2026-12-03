using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Admin.Modules;

public interface IModuleTransferService
{
    Task<Result> TransferAsync(Guid moduleId, TransferModuleRequest request, CancellationToken cancellationToken);
}
