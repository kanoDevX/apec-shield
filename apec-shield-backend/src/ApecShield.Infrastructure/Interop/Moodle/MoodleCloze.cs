using System.Globalization;
using System.Text;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Interop.Moodle;

/// <summary>
/// Moodle "Embedded answers (Cloze)" ↔ fill-in-the-blanks. Each <c>{weight:TYPE:answers}</c> becomes a blank
/// <c>[[bN]]</c>; its accepted answers are the 100 % answers. Choice and numerical sub-questions become text blanks
/// that accept the correct text (reported as a loss).
/// </summary>
internal static class MoodleCloze
{
    private static readonly string[] ShortTypes = ["SHORTANSWER", "SA", "MW", "SHORTANSWER_C", "SAC", "MWC"];
    private static readonly string[] NumericTypes = ["NUMERICAL", "NM"];

    /// <summary>Returns the text with placeholders and the key, or <c>null</c> when there is no valid embedded answer.</summary>
    public static (string Text, FillInTheBlanksKey Key)? Parse(string html, List<string> notes)
    {
        ArgumentNullException.ThrowIfNull(html);
        ArgumentNullException.ThrowIfNull(notes);
        var text = new StringBuilder();
        var blanks = new List<BlankKey>();
        var caseSensitive = false;
        var index = 0;
        while (index < html.Length)
        {
            var open = html.IndexOf('{', index);
            var close = open < 0 ? -1 : ClosingBrace(html, open);
            var parsed = close < 0 ? null : Embedded(html[(open + 1)..close], notes);
            if (parsed is null)
            {
                text.Append(open < 0 ? html[index..] : html[index..(open + 1)]);
                index = open < 0 ? html.Length : open + 1;
                continue;
            }

            text.Append(html[index..open]);
            var id = $"b{blanks.Count + 1}";
            text.Append("[[").Append(id).Append("]]");
            blanks.Add(new BlankKey(id, parsed.Value.Accepted));
            caseSensitive |= parsed.Value.CaseSensitive;
            index = close + 1;
        }

        return blanks.Count == 0 ? null : (text.ToString(), new FillInTheBlanksKey(blanks, CaseSensitive: caseSensitive));
    }

    /// <summary>Writes a fill-in-the-blanks text back as Cloze (short-answer sub-questions, weight 1).</summary>
    public static string Write(string text, FillInTheBlanksKey key)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(key);
        var type = key.CaseSensitive ? "SHORTANSWER_C" : "SHORTANSWER";
        foreach (var blank in key.Blanks)
        {
            var answers = string.Join('~', blank.Accepted.Select(a => "=" + Escape(a)));
            text = text.Replace($"[[{blank.Id}]]", $"{{1:{type}:{answers}}}", StringComparison.Ordinal);
        }

        return text;
    }

    private static (List<string> Accepted, bool CaseSensitive)? Embedded(string body, List<string> notes)
    {
        var parts = body.Split(':', 3);
        if (parts.Length != 3 || (parts[0].Length > 0 && !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out _)))
        {
            return null;
        }

        var type = parts[1].Trim().ToUpperInvariant();
        var answers = SplitAnswers(parts[2]);
        var accepted = answers.Where(a => a.Fraction >= 100).Select(a => a.Text).Where(a => a.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (accepted.Count == 0)
        {
            return null;
        }

        if (answers.Any(a => a.Fraction is > 0 and < 100))
        {
            notes.Add(InteropCodes.PartialCreditDropped);
        }

        if (answers.Any(a => a.HadFeedback))
        {
            notes.Add(InteropCodes.FeedbackDropped);
        }

        if (NumericTypes.Contains(type, StringComparer.Ordinal))
        {
            notes.Add(InteropCodes.EmbeddedNumericAsText);
            accepted = accepted.ConvertAll(a => a.Split(':')[0]);
        }
        else if (!ShortTypes.Contains(type, StringComparer.Ordinal))
        {
            notes.Add(InteropCodes.EmbeddedChoiceAsText);
        }

        return (accepted, type.EndsWith('C') && ShortTypes.Contains(type, StringComparer.Ordinal));
    }

    private static List<(string Text, decimal Fraction, bool HadFeedback)> SplitAnswers(string answers)
    {
        var result = new List<(string, decimal, bool)>();
        foreach (var raw in SplitUnescaped(answers, '~'))
        {
            var answer = raw;
            decimal fraction = 0;
            if (answer.StartsWith('='))
            {
                fraction = 100;
                answer = answer[1..];
            }
            else if (answer.StartsWith('%') && answer.IndexOf('%', 1) is var end and > 0
                     && decimal.TryParse(answer[1..end], NumberStyles.Number, CultureInfo.InvariantCulture, out var percent))
            {
                fraction = percent;
                answer = answer[(end + 1)..];
            }

            var feedback = SplitUnescaped(answer, '#');
            result.Add((Unescape(feedback[0]).Trim(), fraction, feedback.Count > 1 && feedback[1].Trim().Length > 0));
        }

        return result;
    }

    private static List<string> SplitUnescaped(string value, char separator)
    {
        var parts = new List<string>();
        var current = new StringBuilder();
        var i = 0;
        while (i < value.Length)
        {
            if (value[i] == '\\' && i + 1 < value.Length)
            {
                current.Append(value, i, 2);
                i += 2;
                continue;
            }

            if (value[i] == separator)
            {
                parts.Add(current.ToString());
                current.Clear();
            }
            else
            {
                current.Append(value[i]);
            }

            i++;
        }

        parts.Add(current.ToString());
        return parts;
    }

    private static int ClosingBrace(string html, int open)
    {
        var i = open + 1;
        while (i < html.Length)
        {
            switch (html[i])
            {
                case '\\':
                    i += 2;
                    continue;
                case '}':
                    return i;
                case '{':
                    return -1;
                default:
                    i++;
                    break;
            }
        }

        return -1;
    }

    private static string Unescape(string value)
    {
        var builder = new StringBuilder(value.Length);
        var i = 0;
        while (i < value.Length)
        {
            if (value[i] == '\\' && i + 1 < value.Length)
            {
                i++;
            }

            builder.Append(value[i]);
            i++;
        }

        return builder.ToString();
    }

    private static string Escape(string value)
    {
        var builder = new StringBuilder(value.Length);
        foreach (var c in value)
        {
            if (c is '}' or '~' or '#' or '\\' or '/' or '"' or '{' or '=' or ':' or '%')
            {
                builder.Append('\\');
            }

            builder.Append(c);
        }

        return builder.ToString();
    }
}
