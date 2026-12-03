namespace ApecShield.Api.Endpoints.Filters;

/// <summary>
/// Endpoint metadata that exempts an endpoint from CSRF validation. Only for machine-to-machine
/// endpoints authenticated by an HMAC signature (the AI service callback), never for browser calls.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
internal sealed class SkipAntiforgeryAttribute : Attribute;
