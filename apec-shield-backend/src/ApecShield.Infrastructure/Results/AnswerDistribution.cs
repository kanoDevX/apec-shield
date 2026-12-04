using System.Globalization;
using ApecShield.Application.Features.Grading;
using ApecShield.Application.Features.Statistics;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Results;

/// <summary>Option frequencies (distractor analysis) and the most common wrong answer of one question.</summary>
internal static class AnswerDistribution
{
    private const string TrueId = "true";
    private const string FalseId = "false";

    public static IReadOnlyList<OptionFrequencyDto> Options(Question question, IReadOnlyList<AttemptQuestion> slots)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(slots);
        if (question.Type == QuestionType.TrueFalse)
        {
            var key = (question.AnswerKey as TrueFalseKey)?.Value;
            return
            [
                new OptionFrequencyDto(TrueId, "True", key == true, slots.Count(s => s.Answer is TrueFalseAnswer { Value: true })),
                new OptionFrequencyDto(FalseId, "False", key == false, slots.Count(s => s.Answer is TrueFalseAnswer { Value: false })),
            ];
        }

        if (question.Type is not (QuestionType.SingleChoice or QuestionType.MultipleChoice))
        {
            return [];
        }

        var counts = slots.SelectMany(s => Selected(s.Answer)).CountBy(id => id).ToDictionary(p => p.Key, p => p.Value);
        return question.Options.OrderBy(o => o.OrderIndex)
            .Select(o => new OptionFrequencyDto(o.Id.ToString(), o.Text, o.IsCorrect, counts.GetValueOrDefault(o.Id)))
            .ToList();
    }

    public static string? MostCommonWrong(Question question, IReadOnlyList<AttemptQuestion> slots, IReadOnlyList<OptionFrequencyDto> options)
    {
        ArgumentNullException.ThrowIfNull(question);
        ArgumentNullException.ThrowIfNull(slots);
        ArgumentNullException.ThrowIfNull(options);
        if (options.Count > 0)
        {
            return options.Where(o => !o.IsCorrect && o.Count > 0).MaxBy(o => o.Count)?.Text;
        }

        var wrong = slots.Where(s => s.Answer is not null && s.IsCorrect == false).Select(s => s.Answer!);
        var texts = question.Type switch
        {
            QuestionType.ShortAnswer => wrong.OfType<ShortAnswerAnswer>()
                .Select(a => AnswerNormalizer.Normalize(a.Text, caseSensitive: false, ignoreDiacritics: false)),
            QuestionType.Numeric => wrong.OfType<NumericAnswer>().Select(a => a.Value.ToString(CultureInfo.InvariantCulture)),
            _ => [],
        };
        return texts.Where(t => t.Length > 0)
            .CountBy(t => t, StringComparer.Ordinal)
            .OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal)
            .Select(p => p.Key)
            .FirstOrDefault();
    }

    private static IEnumerable<Guid> Selected(QuestionAnswer? answer) => answer switch
    {
        SingleChoiceAnswer single => [single.OptionId],
        MultipleChoiceAnswer multiple => multiple.OptionIds,
        _ => [],
    };
}
