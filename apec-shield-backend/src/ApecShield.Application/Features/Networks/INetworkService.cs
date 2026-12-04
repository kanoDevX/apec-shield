using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Networks;

/// <summary>Named networks: managed by Admin, listed for teachers who restrict tests to them (F08).</summary>
public interface INetworkService
{
    Task<IReadOnlyList<NetworkDto>> ListAsync(CancellationToken cancellationToken);

    Task<Result<NetworkDto>> CreateAsync(SaveNetworkRequest request, CancellationToken cancellationToken);

    Task<Result<NetworkDto>> UpdateAsync(Guid id, SaveNetworkRequest request, CancellationToken cancellationToken);

    /// <summary>Refused with <c>NETWORK_IN_USE</c> while a test is restricted to the network.</summary>
    Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken);
}
