namespace ApecShield.Api.Endpoints.Filters;

/// <summary>
/// Endpoint metadata that exempts an endpoint from CSRF validation. Only for machine-to-machine
/// endpoints authenticated by an HMAC signature (the AI service callback) and for the exam
/// <c>beacon</c>: <c>navigator.sendBeacon</c> cannot set headers, so that endpoint instead requires the
/// exam session cookie (SameSite=Strict), a same-origin <c>Sec-Fetch-Site</c>/<c>Origin</c> header and
/// the attempt id in the body. It can only record a page-unload event, never change answers.
/// </summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Class, AllowMultiple = false)]
internal sealed class SkipAntiforgeryAttribute : Attribute;
