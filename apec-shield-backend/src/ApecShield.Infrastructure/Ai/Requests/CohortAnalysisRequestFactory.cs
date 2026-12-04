using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Infrastructure.Ai.Contracts;

namespace ApecShield.Infrastructure.Ai.Requests;

/// <summary>
/// Builds the cohort (collusion) request (spec §12.6). Answers become opaque tokens keyed by question, so equal
/// answers match without revealing content; essay texts are included for the AI service's local comparison only.
/// Times are ms after the earliest start in the cohort (the test epoch).
/// </summary>
internal static class CohortAnalysisRequestFactory
{
    public static CohortAnalysisRequest Create(Guid jobId, string language, CohortAnalysisSource source, PseudonymMap map,
        IPseudonymizer pseudonymizer)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(map);
        ArgumentNullException.ThrowIfNull(pseudonymizer);
        var epoch = source.Attempts.Count == 0 ? DateTimeOffset.UnixEpoch : source.Attempts.Min(a => a.StartedAt);
        var questionRefs = new Dictionary<Guid, string>();
        string QuestionRef(Guid id)
        {
            if (!questionRefs.TryGetValue(id, out var reference))
            {
                reference = map.Add(PseudonymKind.Question, id);
                questionRefs[id] = reference;
            }

            return reference;
        }

        var attempts = new List<CohortAttempt>(source.Attempts.Count);
        var essays = new List<CohortEssay>();
        foreach (var attempt in source.Attempts.OrderBy(a => a.StartedAt))
        {
            var attemptRef = map.Add(PseudonymKind.Attempt, attempt.Id);
            var answers = new List<CohortAnswer>();
            foreach (var row in attempt.Questions.Where(q => q.Answer is not null && q.AnsweredAt is not null).OrderBy(q => q.Position))
            {
                var questionRef = QuestionRef(row.QuestionId);
                answers.Add(new CohortAnswer(questionRef, pseudonymizer.AnswerToken(row.QuestionId, Canonical(row.Answer!)),
                    row.IsCorrect, AttemptAnalysisRequestFactory.Offset(row.AnsweredAt!.Value, epoch)));
                if (row.Answer is EssayAnswer { Text: { } text } && !string.IsNullOrWhiteSpace(text))
                {
                    essays.Add(new CohortEssay(attemptRef, questionRef, text.Trim()));
                }
            }

            attempts.Add(new CohortAttempt(attemptRef, AttemptAnalysisRequestFactory.Offset(attempt.StartedAt, epoch), answers));
        }

        return new CohortAnalysisRequest(jobId, map.Add(PseudonymKind.Test, source.Test.Id), language, attempts, essays);
    }

    /// <summary>Canonical form: selections are order-insensitive and essays compare case- and spacing-insensitively.</summary>
    private static string Canonical(QuestionAnswer answer) => answer switch
    {
        MultipleChoiceAnswer choice => DomainJson.Serialize<QuestionAnswer>(choice with { OptionIds = choice.OptionIds.Order().ToList() }),
        EssayAnswer essay => "essay:" + string.Join(' ',
            essay.Text.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).ToUpperInvariant(),
        _ => DomainJson.Serialize(answer),
    };
}
