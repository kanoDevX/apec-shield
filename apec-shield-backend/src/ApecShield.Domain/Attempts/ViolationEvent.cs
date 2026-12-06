using ApecShield.Domain.Common;

namespace ApecShield.Domain.Attempts;

/// <summary>Append-only record of a violation or integrity signal.</summary>
public sealed class ViolationEvent : Entity
{
    private ViolationEvent()
    {
    }

    public Guid AttemptId { get; private set; }

    public ViolationType Type { get; private set; }

    public DateTimeOffset? ClientTimestamp { get; private set; }

    public DateTimeOffset ServerTimestamp { get; private set; }

    public int? DurationMs { get; private set; }

    /// <summary>Small, sanitized JSON with context (never free text from the client).</summary>
    [PersonalData(Purpose = "Exam integrity: what happened (event details, no screen content)", Retention = "Retention.ExamEvidenceYears (default 3 years)")]
    public string? DetailsJson { get; private set; }

    public ViolationAction ActionTaken { get; private set; }

    public static ViolationEvent Record(Guid attemptId, ViolationType type, DateTimeOffset serverNow,
        ViolationAction action, DateTimeOffset? clientTimestamp = null, int? durationMs = null, string? detailsJson = null)
    {
        Guard.That(detailsJson is null || detailsJson.Length <= DomainLimits.SmallJson, "VIOLATION_DETAILS_TOO_LARGE");
        Guard.That(durationMs is null or >= 0, "VIOLATION_DURATION_INVALID");
        return new ViolationEvent
        {
            AttemptId = Guard.NotEmpty(attemptId, "ATTEMPT_ID_REQUIRED"),
            Type = type,
            ServerTimestamp = serverNow,
            ClientTimestamp = clientTimestamp,
            DurationMs = durationMs,
            DetailsJson = detailsJson,
            ActionTaken = action,
        };
    }
}
