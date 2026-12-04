using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Questions;
using ApecShield.Infrastructure.Ai.Contracts;

namespace ApecShield.Infrastructure.Ai.Requests;

/// <summary>
/// Builds the pseudonymized attempt-analysis request (spec §12.5) from domain data. Only refs, enum names and numbers
/// leave the API: no ids, names, logins, IP hashes, user agents, answer content or violation details.
/// </summary>
internal static class AttemptAnalysisRequestFactory
{
    public static AttemptAnalysisRequest Create(Guid jobId, string language, AttemptAnalysisSource source, PseudonymMap map)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(map);
        var attempt = source.Attempt;
        var started = attempt.StartedAt;
        var ended = attempt.SubmittedAt ?? attempt.EndedAt ?? started;
        var questions = source.Questions.ToDictionary(q => q.Id);
        var refs = attempt.Questions.ToDictionary(q => q.QuestionId, q => map.Add(PseudonymKind.Question, q.QuestionId));

        var rows = attempt.Questions.Where(q => questions.ContainsKey(q.QuestionId)).OrderBy(q => q.Position)
            .Select(q => Question(q, questions[q.QuestionId], refs[q.QuestionId], started)).ToList();
        var visits = source.Visits.Where(v => refs.ContainsKey(v.QuestionId)).OrderBy(v => v.EnteredAt)
            .Select(v => new AnalysisVisit(refs[v.QuestionId], Offset(v.EnteredAt, started),
                v.LeftAt is { } left ? Offset(left, started) : null))
            .ToList();
        var violations = source.Violations.OrderBy(v => v.ServerTimestamp)
            .Select(v => new AnalysisViolation(v.Type, Offset(v.ServerTimestamp, started), v.DurationMs, v.ActionTaken))
            .ToList();

        return new AttemptAnalysisRequest(
            jobId,
            map.Add(PseudonymKind.Attempt, attempt.Id),
            map.Add(PseudonymKind.Test, source.Test.Id),
            language,
            attempt.Status,
            source.Test.DurationMinutes * 60,
            (int)Math.Max(0, (ended - started).TotalSeconds),
            rows,
            visits,
            violations,
            Baseline(source, refs));
    }

    private static AnalysisQuestion Question(AttemptQuestion row, Question question, string reference, DateTimeOffset started) =>
        new(reference,
            row.Position,
            question.Type,
            question.Difficulty,
            TextMetrics.WordCount(question.Text),
            question.Options.Count,
            question.Points,
            row.IsCorrect,
            row.PointsAwarded,
            row.TotalTimeMs,
            row.VisitCount,
            row.AnswerChangeCount,
            row.FirstViewedAt is { } viewed ? Offset(viewed, started) : null,
            row.AnsweredAt is { } answered ? Offset(answered, started) : null,
            row.QuestionDeadlineAt is not null && question.TimeLimitSeconds is { } limit ? limit * 1000L : null);

    private static CohortBaseline Baseline(AttemptAnalysisSource source, Dictionary<Guid, string> refs)
    {
        var perQuestion = source.CohortRows.Where(r => refs.ContainsKey(r.QuestionId)).GroupBy(r => r.QuestionId)
            .Select(g =>
            {
                var times = g.Where(r => r.VisitCount > 0).Select(r => r.TotalTimeMs).Order().ToList();
                var graded = g.Where(r => r.IsCorrect is not null).ToList();
                return new CohortQuestionStats(refs[g.Key],
                    Percentile(times, 0.5), Percentile(times, 0.25), Percentile(times, 0.75),
                    graded.Count == 0 ? 0 : Math.Round(graded.Count(r => r.IsCorrect == true) / (double)graded.Count, 4));
            })
            .OrderBy(s => s.QuestionRef, StringComparer.Ordinal)
            .ToList();
        return new CohortBaseline(source.CohortAttempts, perQuestion);
    }

    /// <summary>Linear interpolation between the closest ranks; 0 for an empty list.</summary>
    internal static long Percentile(IReadOnlyList<long> sorted, double p)
    {
        if (sorted.Count == 0)
        {
            return 0;
        }

        var rank = p * (sorted.Count - 1);
        var lower = (int)Math.Floor(rank);
        var upper = (int)Math.Ceiling(rank);
        return (long)Math.Round(sorted[lower] + ((sorted[upper] - sorted[lower]) * (rank - lower)));
    }

    internal static long Offset(DateTimeOffset at, DateTimeOffset origin) => Math.Max(0, (long)(at - origin).TotalMilliseconds);
}
