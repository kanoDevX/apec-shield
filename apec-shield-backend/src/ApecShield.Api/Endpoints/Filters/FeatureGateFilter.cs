using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Settings;

namespace ApecShield.Api.Endpoints.Filters;

/// <summary>
/// <c>[FeatureGate]</c> for minimal APIs (F17): while the feature flag is off the endpoint answers
/// <c>403 FEATURE_DISABLED</c> before anything else runs. Flags come from Microsoft.FeatureManagement (database provider).
/// </summary>
internal sealed class FeatureGateFilter(string feature) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var features = context.HttpContext.RequestServices.GetRequiredService<IFeatureFlagService>();
        return await features.IsEnabledAsync(feature, context.HttpContext.RequestAborted)
            ? await next(context)
            : Error.Forbidden(FeatureNames.DisabledCode).ToProblem();
    }
}
