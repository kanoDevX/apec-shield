using ApecShield.Application.Common.Access;
using ApecShield.Domain.Modules;

namespace ApecShield.Api.Endpoints.Filters;

/// <summary>
/// Endpoint metadata: the route value <see cref="Parameter"/> is the id of a <see cref="Resource"/>; reading (GET, HEAD)
/// needs <see cref="Read"/>, any other method <see cref="Write"/> unless the endpoint sets <see cref="ModulePermissionOverride"/>.
/// </summary>
internal sealed record ModuleAccessRule(ModuleResource Resource, string Parameter, ModulePermission Read, ModulePermission Write);
