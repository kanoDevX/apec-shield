namespace ApecShield.Application.Features.Networks;

/// <summary>Create or replace a named network: a name and 1–20 CIDR ranges (IPv4 or IPv6, not <c>/0</c>).</summary>
public sealed record SaveNetworkRequest(string Name, IReadOnlyList<string> Cidrs);
