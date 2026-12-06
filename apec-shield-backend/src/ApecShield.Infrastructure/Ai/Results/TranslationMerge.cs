using System.Text.Json;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Ai.Contracts;

namespace ApecShield.Infrastructure.Ai.Results;

/// <summary>
/// Puts a translated question on top of its original: only text is taken from the translation. Type, points,
/// difficulty, which options are correct and every answer key without text come from the original, so a translation
/// can never change how a question is scored. Anything that does not fit falls back to the original, with a warning.
/// </summary>
internal static class TranslationMerge
{
    public const string OptionsNotTranslated = "OPTIONS_NOT_TRANSLATED";
    public const string AnswerKeyNotTranslated = "ANSWER_KEY_NOT_TRANSLATED";
    public const string PlaceholdersMissing = "PLACEHOLDERS_MISSING";

    public static DraftQuestion Merge(DraftQuestion translated, Question original)
    {
        ArgumentNullException.ThrowIfNull(translated);
        ArgumentNullException.ThrowIfNull(original);
        var warnings = new List<string>(translated.Warnings ?? []);
        var text = translated.Text;
        if (original.AnswerKey is CalculatedKey calculated
            && !calculated.Variables.All(v => text.Contains('{' + v.Name + '}', StringComparison.Ordinal)))
        {
            text = original.Text;
            warnings.Add(PlaceholdersMissing);
        }

        return translated with
        {
            Type = original.Type,
            Text = text,
            Points = original.Points,
            Difficulty = original.Difficulty,
            AnswerSource = "Marked",
            Options = Options(translated.Options, original, warnings),
            AnswerKey = Key(translated.AnswerKey, original.AnswerKey, original.Type, warnings),
            Warnings = warnings.Count == 0 ? null : warnings.Distinct(StringComparer.Ordinal).ToList(),
            SourcePage = null,
            SourceQuote = null,
            BloomLevel = null,
        };
    }

    private static List<DraftOption>? Options(IReadOnlyList<DraftOption>? translated, Question original, List<string> warnings)
    {
        var options = original.Options.OrderBy(o => o.OrderIndex).ToList();
        if (options.Count == 0)
        {
            return null;
        }

        if (translated is { } list && list.Count == options.Count && list.All(o => !string.IsNullOrWhiteSpace(o.Text)))
        {
            return options.Select((o, i) => new DraftOption(list[i].Text, o.IsCorrect)).ToList();
        }

        warnings.Add(OptionsNotTranslated);
        return options.ConvertAll(o => new DraftOption(o.Text, o.IsCorrect));
    }

    /// <summary>Only keys that hold text (accepted answers, blanks, matching pairs, the rubric) are taken from the translation.</summary>
    private static JsonElement? Key(JsonElement? translated, AnswerKey? original, QuestionType type, List<string> warnings)
    {
        if (original is null)
        {
            return null;
        }

        if (original is ShortAnswerKey or FillInTheBlanksKey or MatchingKey or EssayKey && translated is { ValueKind: JsonValueKind.Object } json)
        {
            try
            {
                if (json.Deserialize<AnswerKey>(DomainJson.Options) is { } key && key.GetType() == original.GetType()
                    && key.Validate(type) is null)
                {
                    return JsonSerializer.SerializeToElement(key, DomainJson.Options);
                }
            }
            catch (JsonException)
            {
                // falls back to the original key below
            }
            catch (NotSupportedException)
            {
                // falls back to the original key below
            }

            warnings.Add(AnswerKeyNotTranslated);
        }

        return JsonSerializer.SerializeToElement(original, DomainJson.Options);
    }
}
