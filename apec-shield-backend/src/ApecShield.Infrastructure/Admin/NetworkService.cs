using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Networks;
using ApecShield.Domain.Networks;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Admin;

/// <summary>Named networks (F08). Changes drop the cached ranges of every test restricted to the network.</summary>
internal sealed class NetworkService(ApecShieldDbContext db, NetworkGuard guard, IAuditLogger audit) : INetworkService
{
    public const string NotFoundCode = "NETWORK_NOT_FOUND";
    public const string NameTakenCode = "NETWORK_NAME_TAKEN";
    public const string InUseCode = "NETWORK_IN_USE";
    private const string Entity = "NamedNetwork";

    public async Task<IReadOnlyList<NetworkDto>> ListAsync(CancellationToken cancellationToken)
    {
        var networks = await db.NamedNetworks.AsNoTracking().OrderBy(n => n.Name).ToListAsync(cancellationToken);
        var counts = await db.TestAllowedNetworks.AsNoTracking()
            .GroupBy(l => l.NetworkId)
            .Select(g => new { g.Key, Count = g.Count() })
            .ToDictionaryAsync(g => g.Key, g => g.Count, cancellationToken);
        return networks.Select(n => ToDto(n, counts.GetValueOrDefault(n.Id))).ToList();
    }

    public async Task<Result<NetworkDto>> CreateAsync(SaveNetworkRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await NameTakenAsync(request.Name, null, cancellationToken))
        {
            return Error.Conflict(NameTakenCode);
        }

        var network = NamedNetwork.Create(request.Name, request.Cidrs);
        db.NamedNetworks.Add(network);
        audit.Add(AuditActions.NetworkCreated, Entity, network.Id.ToString(), new { network.Name, network.Cidrs });
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(network, 0);
    }

    public async Task<Result<NetworkDto>> UpdateAsync(Guid id, SaveNetworkRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var network = await db.NamedNetworks.SingleOrDefaultAsync(n => n.Id == id, cancellationToken);
        if (network is null)
        {
            return Error.NotFound(NotFoundCode);
        }

        if (await NameTakenAsync(request.Name, id, cancellationToken))
        {
            return Error.Conflict(NameTakenCode);
        }

        network.Update(request.Name, request.Cidrs);
        audit.Add(AuditActions.NetworkUpdated, Entity, id.ToString(), new { network.Name, network.Cidrs });
        await db.SaveChangesAsync(cancellationToken);
        var tests = await db.TestAllowedNetworks.AsNoTracking().Where(l => l.NetworkId == id).Select(l => l.TestId)
            .ToListAsync(cancellationToken);
        tests.ForEach(guard.Forget);
        return ToDto(network, tests.Count);
    }

    public async Task<Result> DeleteAsync(Guid id, CancellationToken cancellationToken)
    {
        var network = await db.NamedNetworks.SingleOrDefaultAsync(n => n.Id == id, cancellationToken);
        if (network is null)
        {
            return Error.NotFound(NotFoundCode);
        }

        if (await db.TestAllowedNetworks.AnyAsync(l => l.NetworkId == id, cancellationToken))
        {
            return Error.Conflict(InUseCode);
        }

        db.NamedNetworks.Remove(network);
        audit.Add(AuditActions.NetworkDeleted, Entity, id.ToString(), new { network.Name });
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private Task<bool> NameTakenAsync(string name, Guid? except, CancellationToken cancellationToken)
    {
        var trimmed = name.Trim();
        return db.NamedNetworks.AnyAsync(n => n.Name == trimmed && n.Id != except, cancellationToken);
    }

    private static NetworkDto ToDto(NamedNetwork network, int testCount) => new(network.Id, network.Name, network.Cidrs, testCount);
}
