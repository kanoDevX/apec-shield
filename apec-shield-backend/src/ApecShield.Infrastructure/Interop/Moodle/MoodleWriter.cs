using System.Globalization;
using System.Net;
using System.Xml.Linq;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Interop.Moodle;

/// <summary>Writes portable questions as Moodle XML <c>&lt;question&gt;</c> elements (Moodle 4.x).</summary>
internal static class MoodleWriter
{
    public static XElement Category(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        var escaped = string.Join('/', path.Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        var full = escaped.Length == 0 ? "$course$/top" : "$course$/top/" + escaped;
        return new XElement("question", new XAttribute("type", "category"), new XElement("category", Text(full)));
    }

    public static XElement Question(PortableQuestion q, int index)
    {
        ArgumentNullException.ThrowIfNull(q);
        var element = new XElement("question", new XAttribute("type", TypeName(q.Type)),
            new XElement("name", Text(Name(q, index))),
            QuestionText(q),
            Html("generalfeedback", q.Explanation ?? string.Empty),
            new XElement("defaultgrade", MoodleText.Number(q.Points)),
            new XElement("penalty", "0"),
            new XElement("hidden", "0"));
        element.Add(Body(q));
        if (q.Tags is { Count: > 0 } tags)
        {
            element.Add(new XElement("tags", tags.Select(t => new XElement("tag", Text(t)))));
        }

        return element;
    }

    private static string TypeName(QuestionType type) => type switch
    {
        QuestionType.SingleChoice or QuestionType.MultipleChoice => "multichoice",
        QuestionType.TrueFalse => "truefalse",
        QuestionType.ShortAnswer => "shortanswer",
        QuestionType.Numeric => "numerical",
        QuestionType.FillInTheBlanks => "cloze",
        QuestionType.Matching => "matching",
        QuestionType.Ordering => "ordering",
        QuestionType.Calculated => "calculated",
        _ => "essay",
    };

    private static IEnumerable<XElement> Body(PortableQuestion q) => (q.Type, q.AnswerKey) switch
    {
        (QuestionType.SingleChoice or QuestionType.MultipleChoice, _) => Choice(q),
        (QuestionType.TrueFalse, TrueFalseKey key) => TrueFalse(key),
        (QuestionType.ShortAnswer, ShortAnswerKey key) =>
            [new XElement("usecase", key.CaseSensitive ? "1" : "0"), .. key.Accepted.Select(a => Answer(100, a, html: false))],
        (QuestionType.Numeric, NumericKey key) => Numeric(key),
        (QuestionType.Matching, MatchingKey key) => Matching(key),
        (QuestionType.Ordering, _) => Ordering(q),
        (QuestionType.Essay, EssayKey key) => Essay(key),
        (QuestionType.Calculated, CalculatedKey key) => MoodleCalculated.Write(key),
        _ => [],
    };

    private static IEnumerable<XElement> Choice(PortableQuestion q)
    {
        var options = q.Options ?? [];
        var single = q.Type == QuestionType.SingleChoice;
        var correct = Math.Max(1, options.Count(o => o.IsCorrect));
        var share = single ? 100 : Math.Round(100m / correct, 5);
        yield return new XElement("single", single ? "true" : "false");
        yield return new XElement("shuffleanswers", "true");
        yield return new XElement("answernumbering", "abc");
        foreach (var option in options)
        {
            yield return Answer(option.IsCorrect ? share : 0, option.Text, html: true);
        }
    }

    private static IEnumerable<XElement> TrueFalse(TrueFalseKey key) =>
        [Answer(key.Value ? 100 : 0, "true", html: false), Answer(key.Value ? 0 : 100, "false", html: false)];

    private static IEnumerable<XElement> Numeric(NumericKey key)
    {
        var answer = Answer(100, key.Value.ToString(CultureInfo.InvariantCulture), html: false);
        answer.Add(new XElement("tolerance", MoodleText.Number(key.Tolerance)));
        yield return answer;
        if (!string.IsNullOrWhiteSpace(key.Unit))
        {
            yield return new XElement("units", new XElement("unit",
                new XElement("multiplier", "1"), new XElement("unit_name", key.Unit)));
            yield return new XElement("unitgradingtype", "0");
            yield return new XElement("showunits", "3");
        }
    }

    private static IEnumerable<XElement> Matching(MatchingKey key) =>
        [
            new XElement("shuffleanswers", "true"),
            .. key.Pairs.Select(p => new XElement("subquestion", new XAttribute("format", "html"),
                Text(WebUtility.HtmlEncode(p.Left)), new XElement("answer", Text(p.Right)))),
        ];

    private static IEnumerable<XElement> Ordering(PortableQuestion q) =>
        [
            new XElement("layouttype", "VERTICAL"),
            new XElement("selecttype", "ALL"),
            new XElement("selectcount", "0"),
            new XElement("gradingtype", "ABSOLUTE_POSITION"),
            .. (q.Options ?? []).Select((o, i) => Answer(i + 1, o.Text, html: true)),
        ];

    private static IEnumerable<XElement> Essay(EssayKey key) =>
        [
            new XElement("responseformat", "editor"),
            new XElement("responserequired", "1"),
            new XElement("responsefieldlines", "15"),
            new XElement("attachments", "0"),
            new XElement("maxwordenabled", "1"),
            new XElement("maxwordlimit", key.MaxWords.ToString(CultureInfo.InvariantCulture)),
            Html("graderinfo", key.Rubric ?? string.Empty),
        ];

    private static XElement QuestionText(PortableQuestion q)
    {
        var html = q.Type == QuestionType.FillInTheBlanks && q.AnswerKey is FillInTheBlanksKey blanks
            ? MoodleCloze.Write(q.Text, blanks)
            : q.Text;
        if (q.Image is null)
        {
            return Html("questiontext", html);
        }

        var name = Path.GetFileName(q.Image.FileName);
        var alt = WebUtility.HtmlEncode(q.Image.AltText ?? string.Empty);
        var field = Html("questiontext", $"{html}<p><img src=\"{MoodleText.PluginFile}{Uri.EscapeDataString(name)}\" alt=\"{alt}\"></p>");
        field.Add(new XElement("file", new XAttribute("name", name), new XAttribute("path", "/"),
            new XAttribute("encoding", "base64"), Convert.ToBase64String(q.Image.Bytes)));
        return field;
    }

    private static XElement Answer(decimal fraction, string text, bool html)
    {
        var answer = new XElement("answer", new XAttribute("fraction", MoodleText.Number(fraction)),
            new XAttribute("format", html ? "html" : "moodle_auto_format"), Text(text));
        answer.Add(new XElement("feedback", new XAttribute("format", "html"), Text(string.Empty)));
        return answer;
    }

    private static XElement Html(string name, string html) =>
        new(name, new XAttribute("format", "html"), html.Length == 0 ? new XElement("text") : new XElement("text", new XCData(html)));

    private static XElement Text(string value) => new("text", value);

    private static string Name(PortableQuestion q, int index)
    {
        if (!string.IsNullOrWhiteSpace(q.Title))
        {
            return q.Title.Trim();
        }

        var plain = RichText.ToPlainText(q.Text).Replace('\n', ' ');
        return plain.Length == 0 ? $"Q{index + 1}" : plain[..Math.Min(plain.Length, 60)];
    }
}
