using ApecShield.Domain.Common;

namespace ApecShield.Domain.Security;

/// <summary>Append-only audit record. Contains identifiers only — no secrets or personal data.</summary>
public sealed class AuditLog
{
    private AuditLog()
    {
        Action = string.Empty;
        EntityType = string.Empty;
    }

    public long Id { get; private set; }

    public Guid? ActorId { get; private set; }

    public string Action { get; private set; }

    public string EntityType { get; private set; }

    public string? EntityId { get; private set; }

    [PersonalData(Purpose = "Accountability: keyed hash of the client address", Retention = "append-only audit log: not deleted automatically")]
    public string? IpHash { get; private set; }

    public DateTimeOffset At { get; private set; }

    public string? DetailsJson { get; private set; }

    public static AuditLog Write(Guid? actorId, string action, string entityType, string? entityId, DateTimeOffset now,
        string? ipHash = null, string? detailsJson = null) => new()
    {
        ActorId = actorId,
        Action = Guard.NotBlank(action, "AUDIT_ACTION_INVALID", DomainLimits.AuditAction),
        EntityType = Guard.NotBlank(entityType, "AUDIT_ENTITY_TYPE_INVALID", DomainLimits.EntityType),
        EntityId = Guard.Optional(entityId, "AUDIT_ENTITY_ID_INVALID", DomainLimits.EntityId),
        IpHash = Guard.Optional(ipHash, "AUDIT_IP_HASH_INVALID", DomainLimits.HashHex),
        At = now,
        DetailsJson = Guard.Optional(detailsJson, "AUDIT_DETAILS_TOO_LARGE", DomainLimits.SmallJson),
    };
}
