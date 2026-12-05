using System.Text.Json;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Applies spec §6.1/§6.2: every event is stored with server time (the client time is kept as
/// information only). A blur shorter than the tolerance becomes <c>BriefFocusLoss</c>. Ending types
/// terminate immediately, or cost a warning in <c>WarnThenTerminate</c> mode until the warnings run
/// out. Log-only types never end an attempt and are rate-limited. Events for an attempt that already
/// ended are stored (terminated / paused) but change nothing. Practice attempts and attempts of a paused classroom
/// session record nothing at all (F10, F07).
/// </summary>
internal sealed class ViolationPolicy(
    ApecShieldDbContext db,
    AttemptFinalizer finalizer,
    LogOnlyEventLimiter limiter,
    IAuditLogger audit,
    ExamPushes pushes,
    INotificationPublisher notifications,
    TimeProvider time) : IViolationPolicy
{
    public async Task<ViolationOutcomeDto> ApplyAsync(Attempt attempt, AntiCheatSettings rules, ViolationReport report,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        ArgumentNullException.ThrowIfNull(rules);
        ArgumentNullException.ThrowIfNull(report);
        var now = time.GetUtcNow();
        var type = Classify(report, rules);
        // Practice records nothing (F10); neither does a classroom session the teacher paused (F07): the room may
        // be told to put pens down and leave the screen, which must not count against anyone.
        if (attempt.IsPractice || (attempt.Status == AttemptStatus.Paused && attempt.ExamSessionId is not null))
        {
            return new ViolationOutcomeDto(ViolationAction.Logged, attempt.Status, 0);
        }

        if (attempt.Status != AttemptStatus.InProgress)
        {
            if (attempt.Status.IsTerminated() || attempt.Status == AttemptStatus.Paused)
            {
                StoreLimited(attempt, type, report, now);
            }

            return Outcome(attempt, rules, ViolationAction.Logged);
        }

        if (!ExamRules.IsEnding(type, rules))
        {
            StoreLimited(attempt, type, report, now);
            return Outcome(attempt, rules, ViolationAction.Logged);
        }

        // A lost connection is not a warning-level offence: it always ends the attempt (as "connection lost", not cheating).
        if (rules.ViolationMode == ViolationMode.WarnThenTerminate && type != ViolationType.HeartbeatLost
            && attempt.WarningCount < rules.MaxWarnings)
        {
            attempt.RecordWarning();
            Store(attempt, type, report, now, ViolationAction.Warned, report.DetailsJson);
            audit.Add(AuditActions.AttemptWarningIssued, "Attempt", attempt.Id.ToString(),
                new { Type = type.ToString(), attempt.WarningCount }, attempt.StudentId);
            var outcome = Outcome(attempt, rules, ViolationAction.Warned);
            pushes.Warning(attempt.Id, type, outcome.WarningsLeft);
            notifications.Publish(new NotificationMessage(NotificationTypes.ViolationAlert, [],
                NotificationPayload.Of(("testId", attempt.TestId), ("attemptId", attempt.Id), ("type", type), ("action", ViolationAction.Warned)),
                NotificationAudience.TeachersOfTest));
            return outcome;
        }

        Store(attempt, type, report, now, ViolationAction.Terminated, report.DetailsJson);
        var ending = type == ViolationType.HeartbeatLost ? AttemptEnding.ConnectionLost : AttemptEnding.Violation;
        await finalizer.FinishAsync(attempt, ending, now, type, cancellationToken);
        return Outcome(attempt, rules, ViolationAction.Terminated);
    }

    private static ViolationType Classify(ViolationReport report, AntiCheatSettings rules) =>
        report.Type == ViolationType.WindowBlur && report.DurationMs is { } duration && duration < rules.BlurToleranceMs
            ? ViolationType.BriefFocusLoss
            : report.Type;

    private static ViolationOutcomeDto Outcome(Attempt attempt, AntiCheatSettings rules, ViolationAction action) =>
        new(action, attempt.Status,
            rules.ViolationMode == ViolationMode.WarnThenTerminate ? Math.Max(0, rules.MaxWarnings - attempt.WarningCount) : 0);

    private void StoreLimited(Attempt attempt, ViolationType type, ViolationReport report, DateTimeOffset now)
    {
        if (!limiter.TryAcquire(attempt.Id, type, out var suppressed))
        {
            return;
        }

        var details = suppressed == 0
            ? report.DetailsJson
            : JsonSerializer.Serialize(new { suppressedBefore = suppressed, details = report.DetailsJson });
        Store(attempt, type, report, now, ViolationAction.Logged, details);
    }

    private void Store(Attempt attempt, ViolationType type, ViolationReport report, DateTimeOffset now, ViolationAction action,
        string? details)
    {
        db.ViolationEvents.Add(ViolationEvent.Record(attempt.Id, type, now, action, report.ClientTimestamp, report.DurationMs,
            details is { Length: > Domain.Common.DomainLimits.SmallJson } ? null : details));
        pushes.MonitorViolation(attempt, type, action, now);
        Observability.ApecTelemetry.Violations.Add(1, new KeyValuePair<string, object?>("type", type.ToString()));
    }
}
