namespace ApecShield.Domain.Tests;

/// <summary>Link of a test to a network it may be taken from (F08).</summary>
public sealed class TestAllowedNetwork
{
    internal TestAllowedNetwork(Guid testId, Guid networkId)
    {
        TestId = testId;
        NetworkId = networkId;
    }

    public Guid TestId { get; private set; }

    public Guid NetworkId { get; private set; }
}
