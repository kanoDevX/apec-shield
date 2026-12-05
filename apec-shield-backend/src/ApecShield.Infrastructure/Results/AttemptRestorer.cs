using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Results;

/// <summary>
/// Restore after a terminated (or timed-out) attempt — runs inside the caller's locked transaction.
/// <para>
/// <c>ResumeSameAttempt</c> (terminated only): the student continues the same attempt with its answers;
/// the clock gets the time that was left plus the extra minutes (at least a minute) and ignores the
/// test window. <c>GrantNewAttempt</c>: the attempt is voided (kept for the record, no longer counted)
/// and a personal override lets the student start a new one even after the window closed.
/// Both write an <see cref="AccessRestoration"/> and an audit record; restoring the same student's
/// access more than <see cref="RestoreResultDto.FrequentThreshold"/> times is flagged to the teacher.
/// </para>
/// </summary>
internal sealed class AttemptRestorer(
    ApecShieldDbContext db,
    OwnedAttempts owned,
    ExamPushes pushes,
    AttemptControlContext context,
    INotificationPublisher notifications)
{
    public async Task<Result<RestoreResultDto>> RestoreAsync(Guid attemptId, RestoreAttemptRequest request,
        CancellationToken cancellationToken)
    {
        var attempt = await owned.FindAsync(attemptId, cancellationToken);
        if (attempt is null)
        {
            return ResultsErrors.AttemptNotFound;
        }

        var now = context.Clock.Now;
        var restored = request.Mode == RestoreMode.ResumeSameAttempt
            ? Resume(attempt, request)
            : await GrantNewAsync(attempt, request, now, cancellationToken);
        if (restored is { } error)
        {
            return error;
        }

        var reason = request.Reason.Trim();
        db.AccessRestorations.Add(AccessRestoration.Create(attempt.Id, owned.TeacherId, request.Mode, request.ExtraMinutes, reason, now));
        var total = 1 + await db.AccessRestorations.CountAsync(r => db.Attempts.Any(a =>
            a.Id == r.AttemptId && a.TestId == attempt.TestId && a.StudentId == attempt.StudentId), cancellationToken);
        context.Audit.Add(AuditActions.AttemptRestored, "Attempt", attempt.Id.ToString(),
            new { attempt.TestId, attempt.StudentId, Mode = request.Mode.ToString(), request.ExtraMinutes, Restorations = total });
        notifications.Publish(new NotificationMessage(NotificationTypes.AccessRestored, [attempt.StudentId],
            NotificationPayload.Of(("testId", attempt.TestId), ("attemptId", attempt.Id), ("mode", request.Mode))));

        await PushAsync(attempt, now, cancellationToken);
        return new RestoreResultDto(attempt.Id, attempt.Status, attempt.RemainingSeconds(now), attempt.RestoreCount,
            total > RestoreResultDto.FrequentThreshold);
    }

    private static Error? Resume(Attempt attempt, RestoreAttemptRequest request)
    {
        if (!attempt.Status.IsTerminated())
        {
            return ResultsErrors.RestoreNotAllowed;
        }

        attempt.AllowResume(request.ExtraMinutes);
        return null;
    }

    private async Task<Error?> GrantNewAsync(Attempt attempt, RestoreAttemptRequest request, DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        if (!attempt.Status.IsTerminated() && attempt.Status != AttemptStatus.AutoSubmittedTimeout)
        {
            return ResultsErrors.RestoreNotAllowed;
        }

        var test = await db.Tests.AsNoTracking().SingleAsync(t => t.Id == attempt.TestId, cancellationToken);
        if (test.Status != TestStatus.Published || test.IsArchived)
        {
            return ResultsErrors.RestoreTestClosed;
        }

        attempt.Void();
        var personal = await db.TestStudentOverrides
            .SingleOrDefaultAsync(o => o.TestId == attempt.TestId && o.StudentId == attempt.StudentId, cancellationToken);
        if (personal is null)
        {
            personal = TestStudentOverride.Create(attempt.TestId, attempt.StudentId);
            db.TestStudentOverrides.Add(personal);
        }

        var window = now.AddHours(context.Clock.Options.GrantedAttemptWindowHours);
        personal.GrantAttempt(owned.TeacherId, request.ExtraMinutes, window > test.AvailableUntil ? window : test.AvailableUntil, now);
        return null;
    }

    private async Task PushAsync(Attempt attempt, DateTimeOffset now, CancellationToken cancellationToken)
    {
        if (attempt.Status == AttemptStatus.Voided)
        {
            pushes.MonitorEnded(attempt);
            return;
        }

        var (fullName, userName) = await owned.NameOfAsync(attempt.StudentId, cancellationToken);
        pushes.MonitorChanged(attempt.TestId, LiveRows.From(attempt, fullName, userName, now, online: false));
    }
}
