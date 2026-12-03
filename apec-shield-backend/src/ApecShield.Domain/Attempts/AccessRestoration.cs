using ApecShield.Domain.Common;

namespace ApecShield.Domain.Attempts;

/// <summary>Audited teacher decision to restore access after a terminated attempt.</summary>
public sealed class AccessRestoration : Entity
{
    private AccessRestoration()
    {
        Reason = string.Empty;
    }

    public Guid AttemptId { get; private set; }

    public Guid TeacherId { get; private set; }

    public RestoreMode Mode { get; private set; }

    public int ExtraMinutes { get; private set; }

    public string Reason { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static AccessRestoration Create(Guid attemptId, Guid teacherId, RestoreMode mode, int extraMinutes,
        string reason, DateTimeOffset now)
    {
        Guard.That(extraMinutes is >= 0 and <= 240, "RESTORE_EXTRA_MINUTES_INVALID");
        return new AccessRestoration
        {
            AttemptId = Guard.NotEmpty(attemptId, "ATTEMPT_ID_REQUIRED"),
            TeacherId = Guard.NotEmpty(teacherId, "TEACHER_ID_REQUIRED"),
            Mode = mode,
            ExtraMinutes = extraMinutes,
            Reason = Guard.NotBlank(reason, "RESTORE_REASON_REQUIRED", DomainLimits.Reason),
            CreatedAt = now,
        };
    }
}
