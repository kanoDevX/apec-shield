using ApecShield.Domain.Common;

namespace ApecShield.Domain.Notifications;

/// <summary>
/// An event written in the same transaction as the change that caused it (transactional outbox, F16). A background
/// dispatcher delivers it at least once; consumers are idempotent. After <see cref="MaxAttempts"/> failures the message is
/// dead-lettered and kept for the operator.
/// </summary>
public sealed class OutboxMessage : Entity
{
    public const int MaxAttempts = 10;

    private static readonly TimeSpan MaxBackoff = TimeSpan.FromHours(1);

    private OutboxMessage()
    {
        Type = string.Empty;
        PayloadJson = string.Empty;
    }

    public string Type { get; private set; }

    public string PayloadJson { get; private set; }

    public DateTimeOffset OccurredAt { get; private set; }

    /// <summary>W3C <c>traceparent</c> of the request that raised the event, so delivery joins the same trace.</summary>
    public string? TraceParent { get; private set; }

    public int Attempts { get; private set; }

    public DateTimeOffset NextAttemptAt { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    public DateTimeOffset? DeadLetteredAt { get; private set; }

    /// <summary>Exception type and short message of the last failure (no payload data).</summary>
    public string? LastError { get; private set; }

    public bool IsPending => ProcessedAt is null && DeadLetteredAt is null;

    public static OutboxMessage Create(string type, string payloadJson, DateTimeOffset now, string? traceParent = null) => new()
    {
        Id = Guid.NewGuid(),
        Type = Guard.NotBlank(type, "OUTBOX_TYPE_INVALID", DomainLimits.EventType),
        PayloadJson = Guard.NotBlank(payloadJson, "OUTBOX_PAYLOAD_INVALID", DomainLimits.OutboxPayload),
        OccurredAt = now,
        NextAttemptAt = now,
        TraceParent = Guard.Optional(traceParent, "OUTBOX_TRACEPARENT_INVALID", DomainLimits.TraceParent),
    };

    public void MarkProcessed(DateTimeOffset now)
    {
        ProcessedAt = now;
        LastError = null;
    }

    /// <summary>Schedules a retry with exponential back-off (2^n seconds, at most an hour) or dead-letters the message.</summary>
    public void Fail(string error, DateTimeOffset now)
    {
        Attempts++;
        LastError = error.Length <= DomainLimits.OutboxError ? error : error[..DomainLimits.OutboxError];
        if (Attempts >= MaxAttempts)
        {
            DeadLetteredAt = now;
            return;
        }

        var delay = TimeSpan.FromSeconds(Math.Pow(2, Attempts));
        NextAttemptAt = now + (delay < MaxBackoff ? delay : MaxBackoff);
    }
}
