using System.Xml.Linq;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Interop.Moodle;

/// <summary>Reads one Moodle <c>&lt;question&gt;</c> element into a portable question.</summary>
internal static class MoodleReader
{
    private const int DefaultEssayWords = 500;

    public static ParsedItem Read(XElement question, string? category)
    {
        ArgumentNullException.ThrowIfNull(question);
        var type = ((string?)question.Attribute("type") ?? string.Empty).Trim().ToLowerInvariant();
        var title = NullIfEmpty(MoodleText.Plain(question.Element("name")));
        if (string.Equals(type, "calculatedmulti", StringComparison.Ordinal))
        {
            return ParsedItem.Unsupported(title, InteropCodes.CalculatedMultiNotSupported);
        }

        if (type is "description" or "random" or "randomsamatch")
        {
            return ParsedItem.Unsupported(title, InteropCodes.NotAQuestion);
        }

        var notes = new List<string>();
        var (text, image) = MoodleText.QuestionText(question, notes);
        var common = new PortableQuestion(QuestionType.Essay, text,
            Points: MoodleText.Number(question.Element("defaultgrade")?.Value, 1),
            Explanation: NullIfEmpty(MoodleText.Html(question.Element("generalfeedback"), notes)),
            Tags: Tags(question), CategoryPath: category, Image: image, Title: title);

        string? reason = null;
        var converted = type switch
        {
            "calculated" or "calculatedsimple" => Calculated(question, common, notes, out reason),
            "multichoice" => Choice(question, common, notes),
            "truefalse" => TrueFalse(question, common),
            "shortanswer" => ShortAnswer(question, common, notes),
            "numerical" => Numeric(question, common, notes),
            "matching" => Matching(question, common, notes),
            "essay" => Essay(question, common, notes),
            "ordering" => Ordering(question, common, notes),
            "cloze" or "multianswer" => Cloze(common, notes),
            _ => null,
        };

        if (converted is null)
        {
            return ParsedItem.Unsupported(title, reason ?? (type.Length == 0 ? InteropCodes.ParseError : InteropCodes.TypeNotSupported));
        }

        if (question.Descendants("feedback").Any(f => MoodleText.Plain(f).Length > 0)
            || question.Elements().Any(e => e.Name.LocalName.EndsWith("feedback", StringComparison.Ordinal)
                                            && !string.Equals(e.Name.LocalName, "generalfeedback", StringComparison.Ordinal)
                                            && MoodleText.Plain(e).Length > 0))
        {
            notes.Add(InteropCodes.FeedbackDropped);
        }

        return ParsedItem.Converted(converted, notes.Distinct(StringComparer.Ordinal).ToList());
    }

    private static PortableQuestion? Calculated(XElement question, PortableQuestion common, List<string> notes, out string? reason)
    {
        (var converted, reason) = MoodleCalculated.Read(question, common, notes);
        return converted;
    }

    private static PortableQuestion? Choice(XElement question, PortableQuestion common, List<string> notes)
    {
        var single = !string.Equals(question.Element("single")?.Value.Trim(), "false", StringComparison.OrdinalIgnoreCase);
        var answers = Answers(question).ToList();
        if (answers.Any(a => a.Fraction < 0))
        {
            notes.Add(InteropCodes.NegativeMarksDropped);
        }

        if (single && answers.Any(a => a.Fraction is > 0 and < 100))
        {
            notes.Add(InteropCodes.PartialCreditDropped);
        }

        var options = answers
            .Select(a => new OptionDraft(MoodleText.Option(a.Element, notes), IsCorrect(single, a.Fraction)))
            .ToList();
        if (options.Count == 0)
        {
            return null;
        }

        var type = single ? QuestionType.SingleChoice : QuestionType.MultipleChoice;
        return common with { Type = type, Options = options, AnswerKey = new ChoiceKey() };
    }

    private static PortableQuestion? TrueFalse(XElement question, PortableQuestion common)
    {
        var correct = Answers(question).FirstOrDefault(a => a.Fraction >= 100);
        if (correct.Element is null)
        {
            return null;
        }

        var value = MoodleText.Plain(correct.Element).ToLowerInvariant() is "true" or "верно" or "правда" or "да";
        return common with { Type = QuestionType.TrueFalse, AnswerKey = new TrueFalseKey(value) };
    }

    private static PortableQuestion? ShortAnswer(XElement question, PortableQuestion common, List<string> notes)
    {
        var answers = Answers(question).ToList();
        if (answers.Any(a => a.Fraction is > 0 and < 100))
        {
            notes.Add(InteropCodes.PartialCreditDropped);
        }

        var accepted = new List<string>();
        foreach (var answer in answers.Where(a => a.Fraction >= 100).Select(a => MoodleText.Plain(a.Element)))
        {
            if (answer.Contains('*', StringComparison.Ordinal))
            {
                notes.Add(InteropCodes.WildcardNotSupported);
                var literal = answer.Replace("*", string.Empty, StringComparison.Ordinal).Trim();
                if (literal.Length == 0)
                {
                    continue;
                }

                accepted.Add(literal);
            }
            else if (answer.Length > 0)
            {
                accepted.Add(answer);
            }
        }

        var caseSensitive = string.Equals(question.Element("usecase")?.Value.Trim(), "1", StringComparison.Ordinal);
        return accepted.Count == 0
            ? null
            : common with
            {
                Type = QuestionType.ShortAnswer,
                AnswerKey = new ShortAnswerKey(accepted.Distinct(StringComparer.Ordinal).ToList(), caseSensitive),
            };
    }

    private static PortableQuestion? Numeric(XElement question, PortableQuestion common, List<string> notes)
    {
        var answers = Answers(question).ToList();
        var correct = answers.FirstOrDefault(a => a.Fraction >= 100 && !string.Equals(MoodleText.Plain(a.Element), "*", StringComparison.Ordinal));
        if (correct.Element is null
            || !decimal.TryParse(MoodleText.Plain(correct.Element), System.Globalization.NumberStyles.Float,
                System.Globalization.CultureInfo.InvariantCulture, out var value))
        {
            return null;
        }

        if (answers.Count(a => a.Fraction > 0) > 1)
        {
            notes.Add(InteropCodes.PartialCreditDropped);
        }

        var tolerance = Math.Abs(MoodleText.Number(correct.Element.Element("tolerance")?.Value, 0));
        var units = question.Element("units")?.Elements("unit").ToList() ?? [];
        if (units.Count > 1)
        {
            notes.Add(InteropCodes.UnitsSimplified);
        }

        var unit = units.Select(u => (u.Element("unit_name")?.Value ?? string.Empty).Trim()).FirstOrDefault(u => u.Length > 0);
        return common with { Type = QuestionType.Numeric, AnswerKey = new NumericKey(value, tolerance, unit) };
    }

    private static PortableQuestion? Matching(XElement question, PortableQuestion common, List<string> notes)
    {
        var pairs = new List<MatchingPair>();
        foreach (var sub in question.Elements("subquestion"))
        {
            var left = RichText.ToPlainText(MoodleText.Html(sub, notes));
            var right = MoodleText.Plain(sub.Element("answer"));
            if (left.Length == 0)
            {
                notes.Add(InteropCodes.DistractorsDropped);
                continue;
            }

            pairs.Add(new MatchingPair($"p{pairs.Count + 1}", left, right));
        }

        return pairs.Count == 0 ? null : common with { Type = QuestionType.Matching, AnswerKey = new MatchingKey(pairs) };
    }

    private static PortableQuestion Essay(XElement question, PortableQuestion common, List<string> notes)
    {
        var limited = string.Equals(question.Element("maxwordenabled")?.Value.Trim(), "1", StringComparison.Ordinal);
        var limit = (int)MoodleText.Number(question.Element("maxwordlimit")?.Value, DefaultEssayWords);
        var words = limited && limit is >= 1 and <= 2000 ? limit : DefaultEssayWords;
        var rubric = NullIfEmpty(MoodleText.Html(question.Element("graderinfo"), notes));
        return common with { Type = QuestionType.Essay, AnswerKey = new EssayKey(words, rubric) };
    }

    private static PortableQuestion? Ordering(XElement question, PortableQuestion common, List<string> notes)
    {
        // qtype_ordering stores the correct position in the fraction; document order breaks ties.
        var options = Answers(question)
            .Select((a, i) => (a, i))
            .OrderBy(x => x.a.Fraction).ThenBy(x => x.i)
            .Select(x => new OptionDraft(MoodleText.Option(x.a.Element, notes), IsCorrect: false))
            .ToList();
        return options.Count == 0
            ? null
            : common with { Type = QuestionType.Ordering, Options = options, AnswerKey = new ChoiceKey() };
    }

    private static PortableQuestion? Cloze(PortableQuestion common, List<string> notes)
    {
        var parsed = MoodleCloze.Parse(common.Text, notes);
        return parsed is null
            ? null
            : common with { Type = QuestionType.FillInTheBlanks, Text = parsed.Value.Text, AnswerKey = parsed.Value.Key };
    }

    private static IEnumerable<(XElement Element, decimal Fraction)> Answers(XElement question) =>
        question.Elements("answer").Select(a => (a, MoodleText.Number((string?)a.Attribute("fraction"), 0)));

    private static List<string>? Tags(XElement question)
    {
        var tags = question.Element("tags")?.Elements("tag").Select(MoodleText.Plain).Where(t => t.Length > 0).ToList();
        return tags is { Count: > 0 } ? tags : null;
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;

    /// <summary>Single choice: only full-credit answers are correct; multiple choice: any positive credit.</summary>
    private static bool IsCorrect(bool single, decimal fraction) => single ? fraction >= 100 : fraction > 0;
}
