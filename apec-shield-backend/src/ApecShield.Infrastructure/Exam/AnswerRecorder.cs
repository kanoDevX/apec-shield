using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Tests;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Auto-save of answers (spec §6.3.6): shape validated against the question type, ids translated from
/// the attempt's opaque ids, stamped with server time; identical payloads are idempotent. Late answers
/// (after the deadline plus network grace) are rejected. Feeds the server-side anomaly signals. A practice answer
/// is final once given and comes back with instant feedback (F10).
/// </summary>
internal sealed class AnswerRecorder(
    ExamSessionGate gate,
    AttemptTimingService timing,
    AttemptQuestionSource source,
    AnswerTranslator translator,
    ServerSignals signals,
    IViolationPolicy policy,
    PracticeFeedback practice,
    ExamClock clock)
{
    /// <summary>Network grace after a question's own deadline (BE11 §2).</summary>
    public static readonly TimeSpan QuestionGrace = TimeSpan.FromSeconds(2);

    public async Task<Result<SaveAnswerResultDto>> SaveAsync(Guid attemptId, int position, SaveAnswerRequest request,
        ExamCaller caller, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.Answer is null)
        {
            return ExamErrors.AnswerRequired;
        }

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

        var slot = await SlotAsync(attempt, test, position, now, cancellationToken);
        if (!slot.IsSuccess)
        {
            return slot.Error;
        }

        var (item, question, openVisit) = slot.Value;
        var real = translator.ToReal(attempt.Id, question, request.Answer);
        if (real is null)
        {
            return ExamErrors.AnswerOptionUnknown;
        }

        if (attempt.IsPractice && item.Answer is not null
            && !string.Equals(DomainJson.Serialize(item.Answer), DomainJson.Serialize(real), StringComparison.Ordinal))
        {
            return ExamErrors.PracticeAnswerFinal;
        }

        var changed = item.SetAnswer(question.Type, real, now);
        if (attempt.IsPractice)
        {
            return new SaveAnswerResultDto(position, item.AnsweredAt ?? now, changed,
                practice.For(attempt, item, question, test.Language));
        }

        var reports = changed ? signals.ForAnswer(attempt.Id, question, openVisit, now, request.ClientSentAt) : [];
        if (signals.ForNetwork(attempt, caller) is { } network)
        {
            reports.Add(network);
        }

        foreach (var report in reports)
        {
            await policy.ApplyAsync(attempt, test.AntiCheat, report, cancellationToken);
        }

        return new SaveAnswerResultDto(position, item.AnsweredAt ?? now, changed);
    }

    /// <summary>The slot at <paramref name="position"/> if its answer may change now (question time, navigation).</summary>
    private async Task<Result<(AttemptQuestion Item, Question Question, QuestionVisit? Visit)>> SlotAsync(Attempt attempt, Test test,
        int position, DateTimeOffset now, CancellationToken cancellationToken)
    {
        var item = attempt.Questions.FirstOrDefault(q => q.Position == position);
        var question = item is null ? null : await source.LoadOneAsync(item.QuestionId, cancellationToken);
        if (item is null || question is null)
        {
            return ExamErrors.PositionInvalid;
        }

        // F06: after the question's own deadline (plus the network grace) its answer is locked.
        if (item.IsQuestionTimeOver(now, QuestionGrace))
        {
            return ExamErrors.QuestionTimeExpired;
        }

        var openVisit = await timing.FindOpenVisitAsync(attempt.Id, cancellationToken);
        if (test.NavigationMode == NavigationMode.Linear && openVisit?.QuestionId != item.QuestionId)
        {
            return ExamErrors.NavigationNotAllowed;
        }

        return (item, question, openVisit);
    }
}
