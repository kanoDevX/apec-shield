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
    public async Task FinishAsync(Attempt attempt, AttemptEnding ending, DateTimeOffset now, ViolationType? violation,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(attempt);
        await timing.CloseAsync(attempt, now, cancellationToken);
        string action;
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
            default:
                attempt.TerminateForViolation(now, (violation ?? ViolationType.ClientTampering).ToString());
                action = AuditActions.AttemptTerminated;
                break;
        }

        await grader.GradeAsync(attempt, cancellationToken);
        audit.Add(action, "Attempt", attempt.Id.ToString(),
            new { attempt.TestId, Status = attempt.Status.ToString(), Reason = attempt.EndedReason }, attempt.StudentId);
        analysis.Enqueue(attempt.Id);
        if (ending != AttemptEnding.Submit)
        {
            pushes.Terminated(attempt.Id, attempt.Status, attempt.EndedReason ?? attempt.Status.ToString());
        }
    }
}
