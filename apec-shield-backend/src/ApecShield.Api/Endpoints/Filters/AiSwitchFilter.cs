using ApecShield.Api.ErrorHandling;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Settings;

namespace ApecShield.Api.Endpoints.Filters;

/// <summary>Every teacher AI endpoint answers <c>403 FEATURE_DISABLED</c> while the <c>Ai.Enabled</c> setting is false.</summary>
internal sealed class AiSwitchFilter(ISystemSettings settings) : IEndpointFilter
{
    public async ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        return await settings.GetBoolAsync(SettingKeys.AiEnabled, context.HttpContext.RequestAborted)
            ? await next(context)
            : Error.Forbidden(FeatureNames.DisabledCode).ToProblem();
    }
}
