using ApecShield.Application.Common.Access;
using ApecShield.Domain.Modules;

namespace ApecShield.Api.Endpoints.Filters;

internal static class ModuleAccessExtensions
{
    /// <summary>Declares the module permissions of an endpoint or a group (see <see cref="ModuleAccessFilter"/>).</summary>
    public static TBuilder RequireModule<TBuilder>(this TBuilder builder, ModuleResource resource, string parameter,
        ModulePermission read, ModulePermission write)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new ModuleAccessRule(resource, parameter, read, write));

    /// <summary>The exact permission of one endpoint, whatever its method (e.g. a POST that only reads).</summary>
    public static TBuilder Needs<TBuilder>(this TBuilder builder, ModulePermission permission)
        where TBuilder : IEndpointConventionBuilder =>
        builder.WithMetadata(new ModulePermissionOverride(permission));

    /// <summary>Tests addressed by the route value <paramref name="parameter"/>: reads need View, changes EditContent.</summary>
    public static TBuilder TestContent<TBuilder>(this TBuilder builder, string parameter = "id")
        where TBuilder : IEndpointConventionBuilder =>
        builder.RequireModule(ModuleResource.Test, parameter, ModulePermission.View, ModulePermission.EditContent);
}
