using System.Globalization;
using System.Text;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Interop.Gift;

/// <summary>
/// Writes one question as GIFT, or <c>null</c> when GIFT cannot express it (ordering, fill-in-the-blanks with more
/// than one blank). Texts are written plain when they are plain, otherwise with the <c>[html]</c> prefix.
/// Images and essay rubrics have no GIFT form and are left out.
/// </summary>
internal static class GiftWriter
{
    public static string? Write(PortableQuestion q)
    {
        ArgumentNullException.ThrowIfNull(q);
        if (q.Type is QuestionType.Ordering or QuestionType.Calculated
            || (q.Type == QuestionType.FillInTheBlanks && q.AnswerKey is not FillInTheBlanksKey { Blanks.Count: 1 }))
        {
            return null;
        }

        var plain = IsPlain(q);
        string T(string html) => GiftSyntax.Escape(plain ? RichText.AsPlain(html)! : html);

        var body = Body(q, T);
        if (body is null)
        {
            return null;
        }

        var builder = new StringBuilder();
        if (Meta(q) is { } meta)
        {
            builder.Append(meta).Append('\n');
        }

        if (!string.IsNullOrWhiteSpace(q.Title))
        {
            builder.Append("::").Append(GiftSyntax.Escape(q.Title.Trim())).Append("::");
        }

        if (!plain)
        {
            builder.Append("[html]");
        }

        var explanation = string.IsNullOrEmpty(q.Explanation) ? string.Empty : "\n####" + T(q.Explanation);
        builder.Append(body.Value.Before).Append(q.Type == QuestionType.FillInTheBlanks ? "{" : " {").Append(body.Value.Answers).Append(explanation).Append("\n}").Append(body.Value.After);
        return builder.ToString();
    }

    private static (string Before, string Answers, string After)? Body(PortableQuestion q, Func<string, string> t) => (q.Type, q.AnswerKey) switch
    {
        (QuestionType.SingleChoice, _) => (t(q.Text), Lines((q.Options ?? []).Select(o => (o.IsCorrect ? "=" : "~") + t(o.Text))), string.Empty),
        (QuestionType.MultipleChoice, _) => (t(q.Text), Multiple(q.Options ?? [], t), string.Empty),
        (QuestionType.TrueFalse, TrueFalseKey key) => (t(q.Text), key.Value ? "TRUE" : "FALSE", string.Empty),
        (QuestionType.ShortAnswer, ShortAnswerKey key) => (t(q.Text), Lines(key.Accepted.Select(a => "=" + GiftSyntax.Escape(a))), string.Empty),
        (QuestionType.Numeric, NumericKey key) => (t(q.Text), "#" + Number(key.Value) + ":" + Number(key.Tolerance), string.Empty),
        (QuestionType.Matching, MatchingKey key) =>
            (t(q.Text), Lines(key.Pairs.Select(p => "=" + GiftSyntax.Escape(p.Left) + " -> " + GiftSyntax.Escape(p.Right))), string.Empty),
        (QuestionType.Essay, _) => (t(q.Text), string.Empty, string.Empty),
        (QuestionType.FillInTheBlanks, FillInTheBlanksKey key) => Blank(q.Text, key, t),
        _ => null,
    };

    private static (string, string, string)? Blank(string text, FillInTheBlanksKey key, Func<string, string> t)
    {
        var blank = key.Blanks[0];
        var marker = $"[[{blank.Id}]]";
        var at = text.IndexOf(marker, StringComparison.Ordinal);
        if (at < 0)
        {
            return null;
        }

        // Converted whole: the marker has no GIFT specials, so it survives escaping and marks the split.
        var converted = t(text);
        var split = converted.IndexOf(marker, StringComparison.Ordinal);
        var answers = Lines(blank.Accepted.Select(a => "=" + GiftSyntax.Escape(a)));
        return (converted[..split], answers, converted[(split + marker.Length)..]);
    }

    private static string Multiple(IReadOnlyList<OptionDraft> options, Func<string, string> t)
    {
        var correct = Math.Max(1, options.Count(o => o.IsCorrect));
        var weight = Number(Math.Round(100m / correct, 5));
        return Lines(options.Select(o => (o.IsCorrect ? $"~%{weight}%" : "~") + t(o.Text)));
    }

    private static string Lines(IEnumerable<string> answers) => string.Concat(answers.Select(a => "\n\t" + a));

    private static string Number(decimal value) => value.ToString("0.#######", CultureInfo.InvariantCulture);

    private static string? Meta(PortableQuestion q)
    {
        var (match, allOrNothing, maxWords, unit) = q.AnswerKey switch
        {
            ShortAnswerKey k => (Flags(k.CaseSensitive, k.IgnoreDiacritics, k.IgnorePunctuation, k.TreatYoAsYe), false, (int?)null, (string?)null),
            FillInTheBlanksKey k => (Flags(k.CaseSensitive, k.IgnoreDiacritics, k.IgnorePunctuation, k.TreatYoAsYe), false, null, null),
            ChoiceKey k => ([], q.Type == QuestionType.MultipleChoice && k.AllOrNothing, null, null),
            EssayKey k => ([], false, k.MaxWords, null),
            NumericKey k => ([], false, null, k.Unit),
            _ => (new List<string>(), false, null, null),
        };
        return GiftMeta.Write(q, match, allOrNothing, maxWords, unit);
    }

    private static List<string> Flags(bool caseSensitive, bool diacritics, bool punctuation, bool yo)
    {
        var flags = new List<string>();
        if (caseSensitive)
        {
            flags.Add("case");
        }

        if (diacritics)
        {
            flags.Add("diacritics");
        }

        if (punctuation)
        {
            flags.Add("punctuation");
        }

        if (!yo)
        {
            flags.Add("noyo");
        }

        return flags;
    }

    private static bool IsPlain(PortableQuestion q) =>
        RichText.AsPlain(q.Text) is not null
        && (q.Explanation is null || RichText.AsPlain(q.Explanation) is not null)
        && (q.Options ?? []).All(o => RichText.AsPlain(o.Text) is not null);
}
