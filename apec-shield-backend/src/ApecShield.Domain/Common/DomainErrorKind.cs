namespace ApecShield.Domain.Common;

/// <summary>Classification of a domain error, independent of transport.</summary>
public enum DomainErrorKind
{
    /// <summary>The request conflicts with the current state (HTTP 409).</summary>
    Conflict = 0,

    /// <summary>The supplied data breaks a business rule (HTTP 400).</summary>
    Validation = 1,
}
