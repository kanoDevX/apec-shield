using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Access;

namespace ApecShield.Api.Endpoints.Filters;

/// <summary>
/// Enforces the module permission (F15) an endpoint declares with <see cref="ModuleAccessExtensions.RequireModule{TBuilder}"/>:
/// a collaborator whose role lacks it gets 403 <c>MODULE_PERMISSION_DENIED</c> before the handler runs. A resource the caller
/// has no role in passes through, so the handler answers 404 exactly as for a missing id (existence is never revealed).
/// Registered once on the teacher route group; endpoints without a rule are not affected.
/// </summary>
internal sealed class ModuleAccessFilter(IModuleAccessPolicy policy) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var http = context.HttpContext;
        var metadata = http.GetEndpoint()?.Metadata;
        if (metadata?.GetMetadata<ModuleAccessRule>() is not { } rule
            || !Guid.TryParse(http.GetRouteValue(rule.Parameter) as string, out var id))
        {
            return await next(context);
        }

        var permission = metadata.GetMetadata<ModulePermissionOverride>()?.Permission
            ?? (HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method) ? rule.Read : rule.Write);
        var decision = await policy.CheckAsync(rule.Resource, id, permission, http.RequestAborted);
        return decision == ModuleAccessDecision.Forbidden ? ModuleAccessErrors.PermissionDenied.ToProblem() : await next(context);
    }
}
