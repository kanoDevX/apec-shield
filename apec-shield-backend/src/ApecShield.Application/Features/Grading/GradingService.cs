using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Application.Features.Grading;

/// <summary>
/// Implements the scoring table of PROJECT_SPEC §5. Points are rounded to 2 decimals (away from zero);
/// an answer of the wrong type or a question without a usable key scores 0.
/// </summary>
public sealed class GradingService : IGradingService
{
    public QuestionGrade Grade(Question question, QuestionAnswer? answer) => Grade(question, answer, expectedValue: null);

    public QuestionGrade Grade(Question question, QuestionAnswer? answer, double? expectedValue)
    {
        ArgumentNullException.ThrowIfNull(question);
        if (question.Type == QuestionType.Essay)
        {
            return QuestionGrade.Manual;
        }

        if (answer is null || answer.QuestionType != question.Type)
        {
            return QuestionGrade.Zero;
        }

        var share = answer switch
        {
            SingleChoiceAnswer single => SingleChoice(question, single),
            MultipleChoiceAnswer multiple => MultipleChoice(question, multiple),
            TrueFalseAnswer trueFalse => question.AnswerKey is TrueFalseKey tf && tf.Value == trueFalse.Value ? 1m : 0m,
            ShortAnswerAnswer text => ShortAnswer(question.AnswerKey as ShortAnswerKey, text),
            NumericAnswer numeric => question.AnswerKey is NumericKey nk && Math.Abs(numeric.Value - nk.Value) <= nk.Tolerance ? 1m : 0m,
            FillInTheBlanksAnswer blanks => Blanks(question.AnswerKey as FillInTheBlanksKey, blanks),
            MatchingAnswer matching => Matching(question.AnswerKey as MatchingKey, matching),
            OrderingAnswer ordering => Ordering(question, ordering),
            CalculatedAnswer calculated => Calculated(question.AnswerKey as CalculatedKey, calculated, expectedValue),
            _ => 0m,
        };

        var points = Math.Round(question.Points * share, 2, MidpointRounding.AwayFromZero);
        return new QuestionGrade(points, share == 1m, PendingManual: false);
    }

    /// <summary>Right when the typed number is within the key's tolerance of this attempt's expected value.</summary>
    private static decimal Calculated(CalculatedKey? key, CalculatedAnswer answer, double? expected) =>
        key is not null && expected is { } value && CalculatedText.TryParseAnswer(answer.Value, out var given) && key.Accepts(given, value)
            ? 1m
            : 0m;

    private static decimal SingleChoice(Question question, SingleChoiceAnswer answer) =>
        question.Options.Any(o => o.Id == answer.OptionId && o.IsCorrect) ? 1m : 0m;

    private static decimal MultipleChoice(Question question, MultipleChoiceAnswer answer)
    {
        var correct = question.Options.Where(o => o.IsCorrect).Select(o => o.Id).ToHashSet();
        if (correct.Count == 0)
        {
            return 0m;
        }

        var known = question.Options.Select(o => o.Id).ToHashSet();
        var selected = answer.OptionIds.Where(known.Contains).ToHashSet();
        if (selected.SetEquals(correct))
        {
            return 1m;
        }

        if (question.AnswerKey is ChoiceKey { AllOrNothing: true })
        {
            return 0m;
        }

        var right = selected.Count(correct.Contains);
        var wrong = selected.Count - right;
        return Math.Max(0m, (decimal)(right - wrong) / correct.Count);
    }

    private static decimal ShortAnswer(ShortAnswerKey? key, ShortAnswerAnswer answer)
    {
        if (key is null)
        {
            return 0m;
        }

        var options = new TextMatchOptions(key.CaseSensitive, key.IgnoreDiacritics, key.IgnorePunctuation, key.TreatYoAsYe);
        var given = AnswerNormalizer.Normalize(answer.Text, options);
        if (given.Length == 0)
        {
            return 0m;
        }

        return key.Accepted.Any(a => string.Equals(AnswerNormalizer.Normalize(a, options), given, StringComparison.Ordinal))
            ? 1m
            : 0m;
    }

    private static decimal Blanks(FillInTheBlanksKey? key, FillInTheBlanksAnswer answer)
    {
        if (key is null || key.Blanks.Count == 0)
        {
            return 0m;
        }

        var options = new TextMatchOptions(key.CaseSensitive, key.IgnoreDiacritics, key.IgnorePunctuation, key.TreatYoAsYe);
        var right = 0;
        foreach (var blank in key.Blanks)
        {
            if (!answer.Blanks.TryGetValue(blank.Id, out var value))
            {
                continue;
            }

            var given = AnswerNormalizer.Normalize(value, options);
            if (given.Length > 0 && blank.Accepted.Any(a =>
                    string.Equals(AnswerNormalizer.Normalize(a, options), given, StringComparison.Ordinal)))
            {
                right++;
            }
        }

        return (decimal)right / key.Blanks.Count;
    }

    private static decimal Matching(MatchingKey? key, MatchingAnswer answer)
    {
        if (key is null || key.Pairs.Count == 0)
        {
            return 0m;
        }

        var right = key.Pairs.Count(p =>
            answer.Pairs.TryGetValue(p.Id, out var chosen) && string.Equals(chosen, p.Id, StringComparison.Ordinal));
        return (decimal)right / key.Pairs.Count;
    }

    private static decimal Ordering(Question question, OrderingAnswer answer)
    {
        var expected = question.Options.OrderBy(o => o.OrderIndex).Select(o => o.Id).ToList();
        if (expected.Count == 0)
        {
            return 0m;
        }

        if (answer.OptionIds.SequenceEqual(expected))
        {
            return 1m;
        }

        if (question.AnswerKey is not ChoiceKey { PartialOrdering: true })
        {
            return 0m;
        }

        var inPlace = expected.Where((id, i) => i < answer.OptionIds.Count && answer.OptionIds[i] == id).Count();
        return (decimal)inPlace / expected.Count;
    }
}
