using System.Diagnostics;
using System.Diagnostics.Metrics;

namespace ApecShield.Infrastructure.Observability;

/// <summary>
/// The custom <see cref="ActivitySource"/> and <see cref="Meter"/> <c>ApecShield.Exam</c> (F18, engineering standards §7).
/// Exported through OpenTelemetry; in Prometheus counters gain the <c>_total</c> suffix
/// (<c>apec_attempts_terminated_total{reason}</c>). Labels are low-cardinality codes — never ids or names.
/// </summary>
public static class ApecTelemetry
{
    public const string Name = "ApecShield.Exam";

    public static readonly ActivitySource Source = new(Name);

    private static readonly Meter Meter = new(Name);

    /// <summary>Attempts in progress on this instance (incremented on start, decremented when an attempt ends).</summary>
    public static readonly UpDownCounter<long> AttemptsActive = Meter.CreateUpDownCounter<long>("apec_attempts_active",
        description: "Attempts in progress started on this instance");

    /// <summary>Ended attempts other than normal submits; <c>reason</c> = Violation, ConnectionLost, ByTeacher or Timeout.</summary>
    public static readonly Counter<long> AttemptsTerminated = Meter.CreateCounter<long>("apec_attempts_terminated",
        description: "Attempts ended by the system or a teacher, by reason");

    public static readonly Counter<long> Violations = Meter.CreateCounter<long>("apec_violations",
        description: "Anti-cheat events recorded, by type");

    public static readonly Histogram<double> AnswerSaveDuration = Meter.CreateHistogram<double>("apec_answer_save_duration_ms",
        description: "Server time to save one answer (lock, validate, persist)",
        advice: new InstrumentAdvice<double> { HistogramBucketBoundaries = [5, 10, 25, 50, 100, 200, 300, 500, 1000, 2500] });

    public static readonly Counter<long> AiJobs = Meter.CreateCounter<long>("apec_ai_jobs",
        description: "AI jobs that reached a final state, by type and status");

    public static readonly Counter<long> NotificationsDelivered = Meter.CreateCounter<long>("apec_notifications_delivered",
        description: "Notifications delivered, by channel");

    public static readonly Counter<long> OutboxFailures = Meter.CreateCounter<long>("apec_outbox_failures",
        description: "Outbox dispatch failures; dead=true when the message was dead-lettered");

    /// <summary>Label value for <see cref="AttemptsTerminated"/>: the status without its "Terminated" prefix.</summary>
    public static string Reason(string status) =>
        status.StartsWith("Terminated", StringComparison.Ordinal) ? status["Terminated".Length..] : status;
}
