using ApecShield.Domain.Common;

namespace ApecShield.Domain.Notifications;

/// <summary>
/// An in-app notification of one user. <see cref="PayloadJson"/> holds identifiers only; the client renders the text.
/// (<see cref="SourceMessageId"/>, <see cref="UserId"/>) is unique, so a message dispatched twice is stored once.
/// </summary>
public sealed class Notification : Entity
{
    private Notification()
    {
        Type = string.Empty;
        PayloadJson = string.Empty;
    }

    public Guid UserId { get; private set; }

    public string Type { get; private set; }

    public string PayloadJson { get; private set; }

    public Guid SourceMessageId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public DateTimeOffset? ReadAt { get; private set; }

    public static Notification Create(Guid userId, string type, string payloadJson, Guid sourceMessageId, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        UserId = Guard.NotEmpty(userId, "NOTIFICATION_USER_REQUIRED"),
        Type = Guard.NotBlank(type, "NOTIFICATION_TYPE_INVALID", DomainLimits.EventType),
        PayloadJson = Guard.NotBlank(payloadJson, "NOTIFICATION_PAYLOAD_INVALID", DomainLimits.SmallJson),
        SourceMessageId = sourceMessageId,
        CreatedAt = now,
    };

    public void MarkRead(DateTimeOffset now) => ReadAt ??= now;
}
