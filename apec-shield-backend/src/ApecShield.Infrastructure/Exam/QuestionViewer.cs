using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;

namespace ApecShield.Infrastructure.Exam;

/// <summary>Serves questions one at a time (moving the timing visit) and the attempt's progress state.</summary>
internal sealed class QuestionViewer(
    ExamSessionGate gate,
    AttemptTimingService timing,
    AttemptQuestionSource source,
    StudentQuestionPresenter presenter,
    ExamClock clock)
{
    public async Task<Result<StudentQuestionDto>> GetAsync(Guid attemptId, int position, ExamCaller caller,
        CancellationToken cancellationToken)
    {
        var opened = await gate.OpenAsync(attemptId, caller, requireInProgress: true, cancellationToken);
        if (!opened.IsSuccess)
        {
            return opened.Error;
        }

        var (attempt, test) = opened.Value;
        var now = clock.Now;
        if (clock.IsPastDeadline(attempt, now))
        {
            return ExamErrors.DeadlinePassed;
        }

        var item = attempt.Questions.FirstOrDefault(q => q.Position == position);
        if (item is null)
        {
            return ExamErrors.PositionInvalid;
        }

        if (test.NavigationMode == NavigationMode.Linear && !LinearAllows(attempt, item))
        {
            return ExamErrors.NavigationNotAllowed;
        }

        var question = await source.LoadOneAsync(item.QuestionId, cancellationToken);
        if (question is null)
        {
            return ExamErrors.PositionInvalid;
        }

        await timing.EnterAsync(attempt, item, now, cancellationToken);
        return presenter.Present(attempt, item, question);
    }

    public async Task<Result<AttemptStateDto>> GetStateAsync(Guid attemptId, ExamCaller caller, CancellationToken cancellationToken)
    {
        var opened = await gate.OpenAsync(attemptId, caller, requireInProgress: false, cancellationToken);
        if (!opened.IsSuccess)
        {
            return opened.Error;
        }

        var (attempt, test) = opened.Value;
        var open = await timing.FindOpenVisitAsync(attempt.Id, cancellationToken);
        var current = open is null ? null : attempt.Questions.FirstOrDefault(q => q.QuestionId == open.QuestionId)?.Position;
        return new AttemptStateDto(
            attempt.Id,
            attempt.Status,
            clock.Now,
            attempt.DeadlineAt,
            attempt.Questions.Count,
            attempt.Questions.Where(q => q.Answer is not null).Select(q => q.Position).Order().ToList(),
            current,
            test.NavigationMode,
            attempt.WarningCount,
            test.AntiCheat.ViolationMode == ViolationMode.WarnThenTerminate ? test.AntiCheat.MaxWarnings : 0);
    }

    /// <summary>Linear mode: stay on the furthest question, or move one forward once it is answered. No going back.</summary>
    private static bool LinearAllows(Attempt attempt, AttemptQuestion target)
    {
        var viewed = attempt.Questions.Where(q => q.FirstViewedAt is not null).ToList();
        if (viewed.Count == 0)
        {
            return target.Position == 1;
        }

        var furthest = viewed.Max(q => q.Position);
        return target.Position == furthest
            || (target.Position == furthest + 1 && attempt.QuestionAt(furthest).AnsweredAt is not null);
    }
}
