namespace ApecShield.Api.Endpoints.Filters;

/// <summary>Endpoint metadata naming the feature flag that gates it (read by the endpoint policy tests).</summary>
internal sealed record RequiredFeature(string Name);
