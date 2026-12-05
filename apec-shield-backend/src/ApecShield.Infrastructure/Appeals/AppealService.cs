using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Notifications;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Appeals;
using ApecShield.Application.Features.Exam;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Appeals;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Configurations;
using ApecShield.Infrastructure.Results;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Appeals;

/// <summary>
/// Appeals (F13). A student appeals one question while the review is visible and the window of the test is open; the
/// owner or a Grader resolves it. Accepting with points regrades the attempt (and with it the gradebook).
/// </summary>
internal sealed class AppealService(
    ApecShieldDbContext db,
    OwnedContent owned,
    ReviewWindow reviewWindow,
    AppealRegrader regrader,
    ExamUnitOfWork unitOfWork,
    AppealReader reader,
    INotificationPublisher notifications,
    ExamClock clock,
    IAuditLogger audit) : IAppealService
{
    private const string Entity = "Appeal";

    public async Task<Result<StudentAppealDto>> CreateAsync(Guid studentId, Guid attemptId, CreateAppealRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var attempt = await db.Attempts.AsNoTracking().Include(a => a.Questions)
            .SingleOrDefaultAsync(a => a.Id == attemptId && a.StudentId == studentId, cancellationToken);
        if (attempt is null)
        {
            return ExamErrors.AttemptNotFound;
        }

        var test = await db.Tests.AsNoTracking().IgnoreQueryFilters(QueryFilters.SoftDeleteOnly)
            .SingleAsync(t => t.Id == attempt.TestId, cancellationToken);
        if (await CheckWindowAsync(attempt, test, cancellationToken) is { } windowError)
        {
            return windowError;
        }

        if (attempt.Questions.All(q => q.QuestionId != request.QuestionId))
        {
            return AppealErrors.QuestionUnknown;
        }

        if (await db.Appeals.AnyAsync(a => a.AttemptId == attemptId && a.QuestionId == request.QuestionId && a.Status == AppealStatus.Open,
                cancellationToken))
        {
            return AppealErrors.OpenExists;
        }

        var appeal = Appeal.Create(attempt.Id, test.Id, request.QuestionId, studentId, request.Text);
        db.Appeals.Add(appeal);
        audit.Add(AuditActions.AppealCreated, Entity, appeal.Id.ToString(), new { attemptId, appeal.TestId, appeal.QuestionId });
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex, AppealConfiguration.OneOpenIndex))
        {
            return AppealErrors.OpenExists;
        }

        return AppealReader.ToStudentDto(appeal);
    }

    public async Task<Result<IReadOnlyList<StudentAppealDto>>> MineAsync(Guid studentId, Guid attemptId, CancellationToken cancellationToken)
    {
        if (!await db.Attempts.AnyAsync(a => a.Id == attemptId && a.StudentId == studentId, cancellationToken))
        {
            return ExamErrors.AttemptNotFound;
        }

        var appeals = await db.Appeals.AsNoTracking().Where(a => a.AttemptId == attemptId && a.StudentId == studentId)
            .OrderBy(a => a.CreatedAt).ToListAsync(cancellationToken);
        return Result<IReadOnlyList<StudentAppealDto>>.Success(appeals.Select(AppealReader.ToStudentDto).ToList());
    }

    public async Task<Result<IReadOnlyList<AppealDto>>> ListAsync(Guid testId, AppealStatus? status, CancellationToken cancellationToken)
    {
        if (!await owned.Tests().AnyAsync(t => t.Id == testId, cancellationToken))
        {
            return ResultsErrors.TestNotFound;
        }

        return Result<IReadOnlyList<AppealDto>>.Success(await reader.ListAsync(testId, status, cancellationToken));
    }

    public async Task<Result<AppealDto>> ResolveAsync(Guid appealId, ResolveAppealRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tests = owned.Tests();
        var appeal = await db.Appeals.SingleOrDefaultAsync(a => a.Id == appealId && tests.Any(t => t.Id == a.TestId), cancellationToken);
        if (appeal is null)
        {
            return AppealErrors.NotFound;
        }

        if (appeal.Status != AppealStatus.Open)
        {
            return Error.Conflict(Appeal.AlreadyResolvedCode);
        }

        var resolved = request.Decision == AppealDecision.Accept && request.Regrade is not null
            ? await ResolveWithRegradeAsync(appeal.AttemptId, appealId, request, cancellationToken)
            : await ResolveOnlyAsync(appeal, request, null, null, cancellationToken);
        if (!resolved.IsSuccess)
        {
            return resolved.Error;
        }

        await NotifyAsync([resolved.Value], cancellationToken);
        return (await reader.ListAsync(resolved.Value.TestId, null, cancellationToken)).Single(a => a.Id == appealId);
    }

    /// <summary>
    /// Regrade and resolution in one transaction under the attempt's lock: the appeal is loaded again inside the unit of
    /// work (it starts with a clean change tracker), so either both are saved or neither.
    /// </summary>
    private Task<Result<Appeal>> ResolveWithRegradeAsync(Guid attemptId, Guid appealId, ResolveAppealRequest request,
        CancellationToken cancellationToken) =>
        unitOfWork.LockedAsync<Result<Appeal>>(attemptId, async ct =>
        {
            var appeal = await db.Appeals.SingleAsync(a => a.Id == appealId, ct);
            if (appeal.Status != AppealStatus.Open)
            {
                return Error.Conflict(Appeal.AlreadyResolvedCode);
            }

            var changed = await regrader.ApplyAsync(attemptId, appeal.QuestionId, request.Regrade!.Points, request.Reply, ct);
            if (!changed.IsSuccess)
            {
                return changed.Error;
            }

            Resolve(appeal, request, changed.Value.Before, changed.Value.After);
            return appeal;
        }, cancellationToken);

    private async Task<Result<Appeal>> ResolveOnlyAsync(Appeal appeal, ResolveAppealRequest request, decimal? before, decimal? after,
        CancellationToken cancellationToken)
    {
        Resolve(appeal, request, before, after);
        await db.SaveChangesAsync(cancellationToken);
        return appeal;
    }

    private void Resolve(Appeal appeal, ResolveAppealRequest request, decimal? before, decimal? after)
    {
        appeal.Resolve(request.Decision == AppealDecision.Accept, request.Reply, owned.TeacherId, clock.Now, before, after);
        audit.Add(AuditActions.AppealResolved, Entity, appeal.Id.ToString(),
            new { appeal.AttemptId, appeal.TestId, appeal.QuestionId, decision = request.Decision.ToString(), before, after });
    }

    public async Task<Result<AcceptForAllResultDto>> AcceptForAllAsync(Guid testId, AcceptForAllRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!await owned.Tests().AnyAsync(t => t.Id == testId, cancellationToken))
        {
            return ResultsErrors.TestNotFound;
        }

        var attemptIds = await db.Attempts.Where(a => a.TestId == testId && AttemptStatusRules.Finished.Contains(a.Status)
                && db.AttemptQuestions.Any(q => q.AttemptId == a.Id && q.QuestionId == request.QuestionId))
            .Select(a => a.Id).ToListAsync(cancellationToken);
        if (attemptIds.Count == 0)
        {
            return AppealErrors.QuestionUnknown;
        }

        var changed = 0;
        var points = new Dictionary<Guid, (decimal? Before, decimal After)>();
        foreach (var attemptId in attemptIds)
        {
            var result = await regrader.SetPointsAsync(attemptId, request.QuestionId, null, request.Reply, cancellationToken);
            if (result.IsSuccess)
            {
                points[attemptId] = (result.Value.Before, result.Value.After);
                changed += result.Value.ScoreChanged ? 1 : 0;
            }
        }

        var open = await db.Appeals.Where(a => a.TestId == testId && a.QuestionId == request.QuestionId && a.Status == AppealStatus.Open)
            .ToListAsync(cancellationToken);
        foreach (var appeal in open)
        {
            var (before, after) = points.GetValueOrDefault(appeal.AttemptId);
            appeal.Resolve(accept: true, request.Reply, owned.TeacherId, clock.Now, before, after);
        }

        audit.Add(AuditActions.AppealAcceptedForAll, "Test", testId.ToString(),
            new { request.QuestionId, attempts = attemptIds.Count, changed, appeals = open.Count });
        await db.SaveChangesAsync(cancellationToken);
        await NotifyAsync(open, cancellationToken);
        return new AcceptForAllResultDto(attemptIds.Count, changed, open.Count);
    }

    /// <summary>Practice attempts, hidden reviews and closed windows cannot be appealed.</summary>
    private async Task<Error?> CheckWindowAsync(Attempt attempt, Test test, CancellationToken cancellationToken)
    {
        if (attempt.IsPractice || test.AppealWindowDays == 0)
        {
            return AppealErrors.Disabled;
        }

        var reviewVisible = attempt.Status.IsFinished() && !attempt.Status.IsTerminated()
            && attempt.GradingStatus != GradingStatus.PendingManual
            && test.ResultVisibility == ResultVisibility.ScoreAndReview
            && await reviewWindow.IsOpenAsync(test, cancellationToken);
        if (!reviewVisible)
        {
            return AppealErrors.ReviewNotVisible;
        }

        var ended = attempt.EndedAt ?? attempt.SubmittedAt ?? attempt.StartedAt;
        return clock.Now > AppealWindow.ClosesAt(ended, test.AvailableUntil, test.AppealWindowDays) ? AppealErrors.WindowClosed : null;
    }

    private async Task NotifyAsync(IReadOnlyList<Appeal> appeals, CancellationToken cancellationToken)
    {
        foreach (var appeal in appeals)
        {
            await notifications.PublishAsync(new NotificationMessage(NotificationTypes.AppealResolved, [appeal.StudentId],
                new Dictionary<string, string>(StringComparer.Ordinal)
                {
                    ["appealId"] = appeal.Id.ToString(),
                    ["attemptId"] = appeal.AttemptId.ToString(),
                    ["status"] = appeal.Status.ToString(),
                }), cancellationToken);
        }
    }
}
