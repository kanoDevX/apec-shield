using ApecShield.Domain.Modules;

namespace ApecShield.Api.Endpoints.Filters;

/// <summary>Endpoint metadata: the exact permission this endpoint needs, whatever its HTTP method.</summary>
internal sealed record ModulePermissionOverride(ModulePermission Permission);
