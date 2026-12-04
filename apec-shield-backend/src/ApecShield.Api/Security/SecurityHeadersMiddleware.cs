namespace ApecShield.Api.Security;

/// <summary>
/// Security headers on every response (spec §10 #02 #18, backend prompt 08 §2). HSTS is added by
/// <c>UseHsts</c> outside Development (<see cref="SecurityHeaders.ConfigureHsts"/>).
/// </summary>
internal sealed class SecurityHeadersMiddleware(RequestDelegate next, IWebHostEnvironment environment)
{
    private readonly bool _development = environment.IsDevelopment();

    public Task InvokeAsync(HttpContext context)
    {
        context.Response.OnStarting(static state =>
        {
            var (http, development) = ((HttpContext, bool))state;
            SecurityHeaders.Apply(http, development);
            return Task.CompletedTask;
        }, (context, _development));

        return next(context);
    }
}
