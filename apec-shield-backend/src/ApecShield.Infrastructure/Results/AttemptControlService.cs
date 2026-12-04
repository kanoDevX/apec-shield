using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Exam;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Results;

/// <summary>
/// Force-end and add-time on the teacher's own attempts. Every change runs under the attempt's row
/// lock in one transaction, is audited, and is pushed to the student's exam client and the teacher's
/// monitor only after the commit. Restores are handled by <see cref="AttemptRestorer"/>.
/// </summary>
internal sealed class AttemptControlService(
    OwnedContent ownedTests,
    OwnedAttempts owned,
    AttemptFinalizer finalizer,
    AttemptRestorer restorer,
    ExamUnitOfWork unitOfWork,
    ExamPushes pushes,
    AttemptControlContext context) : IAttemptControlService
{
    public Task<Result<RestoreResultDto>> RestoreAsync(Guid attemptId, RestoreAttemptRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return unitOfWork.LockedAsync(attemptId, ct => restorer.RestoreAsync(attemptId, request, ct), cancellationToken);
    }

    public Task<Result<AttemptTimeDto>> ForceEndAsync(Guid attemptId, TeacherActionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return unitOfWork.LockedAsync<Result<AttemptTimeDto>>(attemptId, async ct =>
        {
            var attempt = await owned.FindAsync(attemptId, ct);
            if (attempt is null)
            {
                return ResultsErrors.AttemptNotFound;
            }

            if (!attempt.Status.IsActive())
            {
                return ResultsErrors.AttemptNotActive;
            }

            var now = context.Clock.Now;
            await finalizer.FinishAsync(attempt, AttemptEnding.ForceEnd, now, violation: null, request.Reason.Trim(), ct);
            return new AttemptTimeDto(attempt.Id, attempt.Status, attempt.DeadlineAt, 0);
        }, cancellationToken);
    }

    public Task<Result<AttemptTimeDto>> AddTimeAsync(Guid attemptId, AddTimeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return unitOfWork.LockedAsync(attemptId, ct => AddTimeCoreAsync(attemptId, request, ct), cancellationToken);
    }

    public async Task<Result<AddTimeAllResultDto>> AddTimeAllAsync(Guid testId, AddTimeRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await ownedTests.Tests().AnyAsync(t => t.Id == testId, cancellationToken))
        {
            return ResultsErrors.TestNotFound;
        }

        var ids = await owned.Query()
            .Where(a => a.TestId == testId && AttemptStatusRules.Active.Contains(a.Status))
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);
        var adjusted = 0;
        foreach (var id in ids)
        {
            var result = await unitOfWork.LockedAsync(id, ct => AddTimeCoreAsync(id, request, ct), cancellationToken);
            if (result.IsSuccess)
            {
                adjusted++;
            }
        }

        return new AddTimeAllResultDto(adjusted);
    }

    private async Task<Result<AttemptTimeDto>> AddTimeCoreAsync(Guid attemptId, AddTimeRequest request, CancellationToken cancellationToken)
    {
        var attempt = await owned.FindAsync(attemptId, cancellationToken);
        if (attempt is null)
        {
            return ResultsErrors.AttemptNotFound;
        }

        if (!attempt.Status.IsActive())
        {
            return ResultsErrors.AttemptNotActive;
        }

        attempt.AddTime(request.Minutes);
        context.Audit.Add(AuditActions.AttemptTimeAdded, "Attempt", attempt.Id.ToString(),
            new { attempt.TestId, request.Minutes, Reason = request.Reason.Trim(), attempt.DeadlineAt });
        if (attempt.Status == AttemptStatus.InProgress)
        {
            pushes.TimeAdjusted(attempt.Id, attempt.DeadlineAt);
        }

        var now = context.Clock.Now;
        var (fullName, userName) = await owned.NameOfAsync(attempt.StudentId, cancellationToken);
        pushes.MonitorChanged(attempt.TestId, LiveRows.From(attempt, fullName, userName, now, context.Heartbeats.IsConnected(attempt.Id)));
        return new AttemptTimeDto(attempt.Id, attempt.Status, attempt.DeadlineAt, attempt.RemainingSeconds(now));
    }
}
