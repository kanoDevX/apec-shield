using ApecShield.Domain.Common;

namespace ApecShield.Domain.Networks;

/// <summary>An address range a test may be restricted to, e.g. "Computer lab 2: 10.12.2.0/24" (F08). Managed by Admin.</summary>
public sealed class NamedNetwork : Entity, IAuditable
{
    private List<string> _cidrs = [];

    private NamedNetwork()
    {
        Name = string.Empty;
    }

    public string Name { get; private set; }

    /// <summary>Canonical CIDR ranges (at least one).</summary>
    public IReadOnlyList<string> Cidrs
    {
        get => _cidrs.AsReadOnly();
        private set => _cidrs = [.. value];
    }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public static NamedNetwork Create(string name, IReadOnlyCollection<string> cidrs)
    {
        var network = new NamedNetwork();
        network.Update(name, cidrs);
        return network;
    }

    public void Update(string name, IReadOnlyCollection<string> cidrs)
    {
        ArgumentNullException.ThrowIfNull(cidrs);
        Guard.That(cidrs.Count is >= 1 and <= DomainLimits.MaxCidrsPerNetwork, "NETWORK_CIDRS_COUNT");
        foreach (var cidr in cidrs)
        {
            var problem = NetworkRange.Problem(cidr);
            Guard.That(problem is null, problem ?? string.Empty, $"'{cidr}' is not a usable CIDR range.");
        }

        Name = Guard.NotBlank(name, "NETWORK_NAME_INVALID", DomainLimits.NetworkName);
        _cidrs = cidrs.Select(NetworkRange.Normalize).Distinct(StringComparer.Ordinal).ToList();
    }
}
