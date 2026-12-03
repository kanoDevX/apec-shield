namespace ApecShield.Application.Features.Auth;

/// <summary>Request metadata needed by auth flows. <see cref="IpHash"/> is a keyed hash, never the raw IP.</summary>
public sealed record ClientContext(string? IpHash, string PartitionKey);
