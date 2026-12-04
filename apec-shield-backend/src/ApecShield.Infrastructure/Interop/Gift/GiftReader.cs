using System.Globalization;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Interop.Gift;

/// <summary>Reads one GIFT question block.</summary>
internal static class GiftReader
{
    private const int DefaultEssayWords = 500;
    private static readonly string[] TrueWords = ["T", "TRUE"];
    private static readonly string[] FalseWords = ["F", "FALSE"];
    private static readonly string[] Formats = ["[html]", "[moodle]", "[plain]", "[markdown]"];

    public static ParsedItem Read(string body, GiftMeta meta, string? category)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(meta);
        var rest = body;
        string? title = null;
        if (rest.StartsWith("::", StringComparison.Ordinal) && GiftSyntax.IndexOfUnescaped(rest, "::", 2) is var end and > 0)
        {
            title = GiftSyntax.Unescape(rest[2..end]).Trim();
            rest = rest[(end + 2)..].TrimStart();
        }

        var open = GiftSyntax.IndexOfUnescaped(rest, "{");
        var close = open < 0 ? -1 : GiftSyntax.IndexOfUnescaped(rest, "}", open + 1);
        if (open < 0 || close < 0)
        {
            return ParsedItem.Unsupported(title, open < 0 ? InteropCodes.NotAQuestion : InteropCodes.ParseError);
        }

        var notes = new List<string>();
        var (html, before) = Format(rest[..open], notes);
        var context = new Context(html, before, rest[(close + 1)..].TrimEnd(), notes, meta);
        var common = new PortableQuestion(QuestionType.Essay, string.Empty,
            Points: meta.Points ?? 1, Difficulty: meta.Difficulty ?? Difficulty.Medium,
            Tags: meta.Tags.Count == 0 ? null : meta.Tags, CategoryPath: category, Title: string.IsNullOrEmpty(title) ? null : title);

        var block = rest[(open + 1)..close];
        var explanationAt = GiftSyntax.IndexOfUnescaped(block, "####");
        if (explanationAt >= 0)
        {
            var explanation = context.Text(block[(explanationAt + 4)..].Trim());
            common = common with { Explanation = explanation.Length == 0 ? null : explanation };
            block = block[..explanationAt];
        }

        var question = Classify(block.Trim(), common, context);
        return question is null
            ? ParsedItem.Unsupported(common.Title, InteropCodes.ParseError)
            : ParsedItem.Converted(question, notes.Distinct(StringComparer.Ordinal).ToList());
    }

    private static PortableQuestion? Classify(string block, PortableQuestion common, Context c)
    {
        if (block.Length == 0)
        {
            return common with { Text = c.Joined(), AnswerKey = new EssayKey(c.Meta.MaxWords is >= 1 and <= 2000 ? c.Meta.MaxWords.Value : DefaultEssayWords) };
        }

        var word = GiftSyntax.SplitUnescaped(block, "#")[0].Trim().ToUpperInvariant();
        if (TrueWords.Contains(word, StringComparer.Ordinal) || FalseWords.Contains(word, StringComparer.Ordinal))
        {
            c.FeedbackIfAny(block, 1);
            return common with { Type = QuestionType.TrueFalse, Text = c.Joined(), AnswerKey = new TrueFalseKey(TrueWords.Contains(word, StringComparer.Ordinal)) };
        }

        if (block.StartsWith('#'))
        {
            return Numeric(block[1..].Trim(), common, c);
        }

        var answers = GiftAnswer.Tokenize(block);
        if (answers.Count == 0)
        {
            return null;
        }

        c.Notes.AddRange(answers.Where(a => a.HadFeedback).Select(_ => InteropCodes.FeedbackDropped));
        if (answers.Exists(a => a.IsEquals && GiftSyntax.IndexOfUnescaped(a.Raw, "->") >= 0))
        {
            return Matching(answers, common, c);
        }

        return answers.TrueForAll(a => a.IsEquals) ? ShortAnswer(answers, common, c) : Choice(answers, common, c);
    }

    private static PortableQuestion? Choice(List<GiftAnswer> answers, PortableQuestion common, Context c)
    {
        var multiple = answers.Count(a => a.IsEquals) > 1 || answers.Exists(a => !a.IsEquals && a.Weight > 0);
        if (answers.Exists(a => a.Weight < 0))
        {
            c.Notes.Add(InteropCodes.NegativeMarksDropped);
        }

        var options = answers.Select(a => new OptionDraft(c.Text(a.Raw), multiple ? a.Weight > 0 : a.Weight >= 100)).ToList();
        var text = !c.HasAfter ? c.Joined() : c.Text(c.Before + " _____ " + c.After);
        return common with
        {
            Type = multiple ? QuestionType.MultipleChoice : QuestionType.SingleChoice,
            Text = text,
            Options = options,
            AnswerKey = new ChoiceKey(AllOrNothing: multiple && c.Meta.AllOrNothing),
        };
    }

    private static PortableQuestion? ShortAnswer(List<GiftAnswer> answers, PortableQuestion common, Context c)
    {
        if (answers.Exists(a => a.Weight < 100))
        {
            c.Notes.Add(InteropCodes.PartialCreditDropped);
        }

        var accepted = answers.Where(a => a.Weight >= 100).Select(a => GiftSyntax.Unescape(a.Raw).Trim())
            .Where(a => a.Length > 0).Distinct(StringComparer.Ordinal).ToList();
        if (accepted.Count == 0)
        {
            return null;
        }

        var m = c.Meta;
        if (c.HasAfter)
        {
            var key = new FillInTheBlanksKey([new BlankKey("b1", accepted)], m.CaseSensitive, m.IgnoreDiacritics, m.IgnorePunctuation, m.TreatYoAsYe);
            return common with { Type = QuestionType.FillInTheBlanks, Text = c.Text(c.Before + "[[b1]]" + c.After), AnswerKey = key };
        }

        return common with
        {
            Type = QuestionType.ShortAnswer,
            Text = c.Joined(),
            AnswerKey = new ShortAnswerKey(accepted, m.CaseSensitive, m.IgnoreDiacritics, m.IgnorePunctuation, m.TreatYoAsYe),
        };
    }

    private static PortableQuestion? Matching(List<GiftAnswer> answers, PortableQuestion common, Context c)
    {
        var pairs = new List<MatchingPair>();
        // Pair sides are plain text in APEC Shield, whatever the question's text format.
        foreach (var raw in answers.Where(a => a.IsEquals).Select(a => a.Raw))
        {
            var arrow = GiftSyntax.IndexOfUnescaped(raw, "->");
            var left = arrow < 0 ? string.Empty : GiftSyntax.Unescape(raw[..arrow]).Trim();
            var right = GiftSyntax.Unescape(arrow < 0 ? raw : raw[(arrow + 2)..]).Trim();
            if (left.Length == 0)
            {
                c.Notes.Add(InteropCodes.DistractorsDropped);
                continue;
            }

            pairs.Add(new MatchingPair($"p{pairs.Count + 1}", left, right));
        }

        return pairs.Count == 0 ? null : common with { Type = QuestionType.Matching, Text = c.Joined(), AnswerKey = new MatchingKey(pairs) };
    }

    private static PortableQuestion? Numeric(string block, PortableQuestion common, Context c)
    {
        string raw;
        if (GiftSyntax.IndexOfUnescaped(block, "=") >= 0)
        {
            var answers = GiftAnswer.Tokenize(block);
            if (answers.Count(a => a.Weight > 0) > 1)
            {
                c.Notes.Add(InteropCodes.PartialCreditDropped);
            }

            raw = answers.Find(a => a.Weight >= 100)?.Raw ?? string.Empty;
        }
        else
        {
            c.FeedbackIfAny(block, 1);
            raw = GiftSyntax.SplitUnescaped(block, "#")[0];
        }

        var value = GiftSyntax.Unescape(raw).Trim();
        var range = value.Split("..");
        var parts = value.Split(':');
        decimal number, tolerance = 0;
        if (range.Length == 2 && TryNumber(range[0], out var low) && TryNumber(range[1], out var high))
        {
            number = (low + high) / 2;
            tolerance = Math.Abs(high - low) / 2;
        }
        else if (!TryNumber(parts[0], out number) || (parts.Length > 1 && !TryNumber(parts[1], out tolerance)))
        {
            return null;
        }

        return common with { Type = QuestionType.Numeric, Text = c.Joined(), AnswerKey = new NumericKey(number, Math.Abs(tolerance), c.Meta.Unit) };
    }

    private static (bool Html, string Text) Format(string before, List<string> notes)
    {
        var text = before.TrimStart();
        var prefix = Formats.FirstOrDefault(f => text.StartsWith(f, StringComparison.OrdinalIgnoreCase));
        if (prefix is null)
        {
            return (false, text);
        }

        if (string.Equals(prefix, "[markdown]", StringComparison.Ordinal))
        {
            notes.Add(InteropCodes.TextFormatSimplified);
        }

        return (string.Equals(prefix, "[html]", StringComparison.OrdinalIgnoreCase), text[prefix.Length..]);
    }

    private static bool TryNumber(string value, out decimal number) =>
        decimal.TryParse(value.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out number);

    /// <summary>Per-question reading state: text format, the text around the answer block, notes and metadata.</summary>
    private sealed record Context(bool Html, string Before, string After, List<string> Notes, GiftMeta Meta)
    {
        /// <summary>Escaped GIFT text → HTML in the question's format.</summary>
        public string Text(string raw)
        {
            var value = GiftSyntax.Unescape(raw).Trim();
            return Html ? value : RichText.FromPlain(value);
        }

        /// <summary>Question text with any text after the answer block appended.</summary>
        public bool HasAfter => After.Trim().Length > 0;

        public string Joined() => Text(HasAfter ? Before + " " + After : Before);

        public void FeedbackIfAny(string block, int parts)
        {
            if (GiftSyntax.SplitUnescaped(block, "#").Skip(parts).Any(f => f.Trim().Length > 0))
            {
                Notes.Add(InteropCodes.FeedbackDropped);
            }
        }
    }
}
