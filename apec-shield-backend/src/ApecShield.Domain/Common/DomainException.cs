namespace ApecShield.Domain.Common;

/// <summary>
/// Thrown when a domain invariant or state transition rule is violated.
/// </summary>
/// <remarks>
/// <see cref="Code"/> is a stable, UPPER_SNAKE error code that is part of the public API contract
/// (see <c>docs/ERROR_CODES.md</c>). Clients translate it; the message is for logs only.
/// </remarks>
public sealed class DomainException : Exception
{
    public DomainException(string code, string? message = null, DomainErrorKind kind = DomainErrorKind.Conflict)
        : base(message ?? code)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(code);
        Code = code;
        Kind = kind;
    }

    public DomainException()
        : this("DOMAIN_ERROR")
    {
    }

    public DomainException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = "DOMAIN_ERROR";
    }

    /// <summary>Stable machine-readable error code, e.g. <c>ATTEMPT_DEADLINE_PASSED</c>.</summary>
    public string Code { get; }

    /// <summary>How the API should classify the error (maps to an HTTP status).</summary>
    public DomainErrorKind Kind { get; }
}
