namespace ApecShield.Api.Endpoints.Filters;

internal static class EndpointFilterExtensions
{
    /// <summary>Validates the request body of type <typeparamref name="T"/> before the handler runs.</summary>
    public static RouteHandlerBuilder Validate<T>(this RouteHandlerBuilder builder) =>
        builder.AddEndpointFilter<ValidationFilter<T>>().ProducesValidationProblem();
}
