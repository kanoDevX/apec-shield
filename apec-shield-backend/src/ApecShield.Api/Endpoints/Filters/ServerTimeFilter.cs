using System.Globalization;

namespace ApecShield.Api.Endpoints.Filters;

/// <summary>
/// Adds <c>X-Server-Time</c> (ISO-8601, UTC) to exam responses. The client computes its clock offset
/// from it; remaining time is always <c>deadlineAt − (Date.now() + offset)</c>, so changing the PC
/// clock has no effect (spec §6.3.8).
/// </summary>
internal sealed class ServerTimeFilter(TimeProvider time) : IEndpointFilter
{
    public const string HeaderName = "X-Server-Time";

    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);
        var response = context.HttpContext.Response;
        response.OnStarting(() =>
        {
            response.Headers[HeaderName] = time.GetUtcNow().ToString("O", CultureInfo.InvariantCulture);
            return Task.CompletedTask;
        });
        return next(context);
    }
}
