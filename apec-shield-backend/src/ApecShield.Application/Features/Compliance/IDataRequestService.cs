using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;
using ApecShield.Domain.Compliance;

namespace ApecShield.Application.Features.Compliance;

/// <summary>Data subject requests (F19): export and erasure, processed by the Admin and audited.</summary>
public interface IDataRequestService
{
    Task<Result<DataRequestDto>> CreateAsync(Guid userId, CreateDataRequestRequest request, CancellationToken cancellationToken);

    Task<IReadOnlyList<DataRequestDto>> MineAsync(Guid userId, CancellationToken cancellationToken);

    Task<PagedResult<DataRequestDto>> ListAsync(DataRequestStatus? status, PageRequest page, CancellationToken cancellationToken);

    Task<Result<DataRequestProcessedDto>> ProcessAsync(Guid requestId, CancellationToken cancellationToken);

    Task<Result<DataRequestDto>> RejectAsync(Guid requestId, RejectDataRequestRequest request, CancellationToken cancellationToken);

    /// <summary>The export zip, once; only for the Admin or the person the data is about.</summary>
    Task<Result<DataExportFile>> DownloadAsync(string token, CancellationToken cancellationToken);
}
