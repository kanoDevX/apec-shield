namespace ApecShield.Application.Common.Auditing;

/// <summary>Writes append-only audit records. Details must contain identifiers only — no secrets or PII.</summary>
public interface IAuditLogger
{
    /// <summary>Adds an audit record to the current unit of work (saved with the caller's changes).</summary>
    void Add(string action, string entityType, string? entityId, object? details = null, Guid? actorId = null);

    /// <summary>Adds and saves immediately (for events without other changes, e.g. failed logins).</summary>
    Task WriteAsync(string action, string entityType, string? entityId, object? details = null, Guid? actorId = null,
        CancellationToken cancellationToken = default);
}
