namespace ApecShield.Application.Common.Results;

/// <summary>
/// An expected failure of a use case. Carries a stable error <see cref="Code"/> that clients translate.
/// </summary>
/// <param name="Code">Stable UPPER_SNAKE code, e.g. <c>TEST_NOT_AVAILABLE</c>.</param>
/// <param name="Type">Category that the API maps to an HTTP status.</param>
/// <param name="Detail">Optional developer-facing detail. Never contains secrets or personal data.</param>
/// <param name="FieldErrors">Optional per-field validation errors.</param>
public sealed record Error(
    string Code,
    ErrorType Type,
    string? Detail = null,
    IReadOnlyList<FieldError>? FieldErrors = null)
{
    public static Error Validation(string code, IReadOnlyList<FieldError>? fields = null, string? detail = null) =>
        new(code, ErrorType.Validation, detail, fields);

    /// <summary>Resource does not exist <b>or is not visible to the caller</b> (never reveal existence).</summary>
    public static Error NotFound(string code = "NOT_FOUND") => new(code, ErrorType.NotFound);

    public static Error Conflict(string code, string? detail = null) => new(code, ErrorType.Conflict, detail);

    public static Error Forbidden(string code = "FORBIDDEN") => new(code, ErrorType.Forbidden);

    public static Error Unauthorized(string code = "UNAUTHORIZED") => new(code, ErrorType.Unauthorized);

    public static Error TooManyRequests(string code = "RATE_LIMITED") => new(code, ErrorType.TooManyRequests);
}
