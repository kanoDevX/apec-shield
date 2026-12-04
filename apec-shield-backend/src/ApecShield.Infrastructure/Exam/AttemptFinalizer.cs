using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// The single way an attempt ends: closes the open visit (so <c>TotalTimeMs</c> is complete), applies
/// the transition, grades what was answered, writes the audit record and queues the AI analysis.
/// </summary>
internal sealed class AttemptFinalizer(
    AttemptTimingService timing,
    AttemptGrader grader,
    IAttemptAnalysisScheduler analysis,
    IAuditLogger audit,
    ExamPushes pushes)
{
    public Task FinishAsync(Attempt attempt, AttemptEnding ending, DateTimeOffset now, ViolationType? violation,
        CancellationToken cancellationToken) =>
        FinishAsync(attempt, ending, now, violation, note: null, cancellationToken);

    /// <summary>Ends the attempt; <paramref name="note"/> (a teacher's reason) goes into the audit record.</summary>
    public async Task FinishAsync(Attempt attempt, AttemptEnding ending, DateTimeOffset now, ViolationType? violation,
        string? note, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        await timing.CloseAsync(attempt, now, cancellationToken);
        string action;
        Guid? actor = attempt.StudentId;
        switch (ending)
        {
            case AttemptEnding.Submit:
                attempt.Submit(now);
                action = AuditActions.AttemptSubmitted;
                break;
            case AttemptEnding.Timeout:
                attempt.AutoSubmit(now);
                action = AuditActions.AttemptAutoSubmitted;
                break;
            case AttemptEnding.ConnectionLost:
                attempt.TerminateConnectionLost(now);
                action = AuditActions.AttemptConnectionLost;
                break;
            case AttemptEnding.ForceEnd:
                attempt.ForceEnd(now);
                action = AuditActions.AttemptForceEnded;
                actor = null; // the signed-in teacher
                break;
            default:
                attempt.TerminateForViolation(now, (violation ?? ViolationType.ClientTampering).ToString());
                action = AuditActions.AttemptTerminated;
                break;
        }

        await grader.GradeAsync(attempt, cancellationToken);
        audit.Add(action, "Attempt", attempt.Id.ToString(),
            new { attempt.TestId, Status = attempt.Status.ToString(), Reason = attempt.EndedReason, Note = note }, actor);
        analysis.Enqueue(attempt.Id);
        pushes.MonitorEnded(attempt);
        if (ending != AttemptEnding.Submit)
        {
            pushes.Terminated(attempt.Id, attempt.Status, attempt.EndedReason ?? attempt.Status.ToString());
        }
    }
}
