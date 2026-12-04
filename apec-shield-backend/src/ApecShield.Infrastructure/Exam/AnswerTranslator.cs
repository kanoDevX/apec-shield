using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Converts answers between the attempt's opaque ids (what the browser sees) and the real option /
/// pair ids (what is stored and graded). An id that does not belong to the question is rejected.
/// </summary>
internal sealed class AnswerTranslator(OpaqueIds ids)
{
    /// <summary>Opaque → real. Returns <see langword="null"/> when the answer references unknown ids.</summary>
    public QuestionAnswer? ToReal(Guid attemptId, Question question, QuestionAnswer answer)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(answer);
        switch (answer)
        {
            case SingleChoiceAnswer single:
                return OptionMap(attemptId, question).TryGetValue(single.OptionId, out var real) ? new SingleChoiceAnswer(real) : null;
            case MultipleChoiceAnswer multiple:
                return MapAll(OptionMap(attemptId, question), multiple.OptionIds) is { } chosen ? new MultipleChoiceAnswer(chosen) : null;
            case OrderingAnswer ordering:
                return MapAll(OptionMap(attemptId, question), ordering.OptionIds) is { } ordered ? new OrderingAnswer(ordered) : null;
            case MatchingAnswer matching:
                return MatchingToReal(attemptId, question, matching);
            case FillInTheBlanksAnswer blanks:
                var known = (question.AnswerKey as FillInTheBlanksKey)?.Blanks.Select(b => b.Id).ToHashSet(StringComparer.Ordinal) ?? [];
                return blanks.Blanks.Keys.All(known.Contains) ? blanks : null;
            default:
                return answer;
        }
    }

    /// <summary>Real → opaque, for returning the saved answer to the student.</summary>
    public QuestionAnswer? ToOpaque(Guid attemptId, Question question, QuestionAnswer? answer)
    {
        ArgumentNullException.ThrowIfNull(question);
        return answer switch
        {
            null => null,
            SingleChoiceAnswer single => new SingleChoiceAnswer(ids.ForOption(attemptId, single.OptionId)),
            MultipleChoiceAnswer multiple => new MultipleChoiceAnswer(multiple.OptionIds.Select(o => ids.ForOption(attemptId, o)).ToList()),
            OrderingAnswer ordering => new OrderingAnswer(ordering.OptionIds.Select(o => ids.ForOption(attemptId, o)).ToList()),
            MatchingAnswer matching => new MatchingAnswer(matching.Pairs.ToDictionary(
                p => ids.ForMatchItem(attemptId, p.Key, right: false),
                p => ids.ForMatchItem(attemptId, p.Value, right: true),
                StringComparer.Ordinal)),
            _ => answer,
        };
    }

    private Dictionary<Guid, Guid> OptionMap(Guid attemptId, Question question) =>
        question.Options.ToDictionary(o => ids.ForOption(attemptId, o.Id), o => o.Id);

    private static List<Guid>? MapAll(Dictionary<Guid, Guid> map, IReadOnlyList<Guid> opaque)
    {
        var result = new List<Guid>(opaque.Count);
        foreach (var id in opaque)
        {
            if (!map.TryGetValue(id, out var real))
            {
                return null;
            }

            result.Add(real);
        }

        return result;
    }

    private MatchingAnswer? MatchingToReal(Guid attemptId, Question question, MatchingAnswer answer)
    {
        if (question.AnswerKey is not MatchingKey key)
        {
            return null;
        }

        var left = key.Pairs.ToDictionary(p => ids.ForMatchItem(attemptId, p.Id, right: false), p => p.Id, StringComparer.Ordinal);
        var right = key.Pairs.ToDictionary(p => ids.ForMatchItem(attemptId, p.Id, right: true), p => p.Id, StringComparer.Ordinal);
        var pairs = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var (l, r) in answer.Pairs)
        {
            if (!left.TryGetValue(l, out var leftId) || !right.TryGetValue(r, out var rightId))
            {
                return null;
            }

            pairs[leftId] = rightId;
        }

        return new MatchingAnswer(pairs);
    }
}
