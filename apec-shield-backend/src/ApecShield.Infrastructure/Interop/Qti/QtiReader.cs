using System.Globalization;
using System.Xml.Linq;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Interop.Qti;

/// <summary>
/// Reads a QTI 2.1 item: choice (TRUE/FALSE identifiers → true/false), text entry (one at the end → short answer or
/// numeric, otherwise fill-in-the-blanks), extended text (essay), order and match interactions.
/// </summary>
internal static class QtiReader
{
    private const int DefaultEssayWords = 500;
    private const string Interaction = "Interaction";
    private static readonly string[] Feedback = ["modalFeedback", "feedbackBlock", "feedbackInline"];

    public static ParsedItem Read(XElement root, Func<string, PortableImage?> image)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(image);
        var item = new QtiItem(root);
        var interactions = item.Body?.Descendants().Where(e => e.Name.LocalName.EndsWith(Interaction, StringComparison.Ordinal)).ToList() ?? [];
        if (interactions.Count == 0)
        {
            return ParsedItem.Unsupported(item.Title, InteropCodes.NotAQuestion);
        }

        var kinds = interactions.Select(i => i.Name.LocalName).Distinct(StringComparer.Ordinal).ToList();
        if (kinds.Count > 1 || (interactions.Count > 1 && !string.Equals(kinds[0], "textEntryInteraction", StringComparison.Ordinal)))
        {
            return ParsedItem.Unsupported(item.Title, InteropCodes.TypeNotSupported);
        }

        var notes = new List<string>();
        if (root.Descendants().Any(e => Feedback.Contains(e.Name.LocalName, StringComparer.Ordinal)))
        {
            notes.Add(InteropCodes.FeedbackDropped);
        }

        var blanks = interactions.Select((x, i) => (x, Id: $"b{i + 1}")).ToDictionary(p => p.x, p => p.Id);
        var (text, picture) = Body(item, blanks, image, notes);
        var common = new PortableQuestion(QuestionType.Essay, text, item.Points, Image: picture, Title: item.Title);
        var question = kinds[0] switch
        {
            "choiceInteraction" => Choice(item, interactions[0], common, notes),
            "textEntryInteraction" => TextEntry(item, interactions, common),
            "extendedTextInteraction" => common with { AnswerKey = new EssayKey(DefaultEssayWords) },
            "orderInteraction" => Order(item, interactions[0], common, notes),
            "matchInteraction" => Match(item, interactions[0], common, notes),
            _ => null,
        };

        if (question is not null)
        {
            return ParsedItem.Converted(question, notes.Distinct(StringComparer.Ordinal).ToList());
        }

        var known = kinds[0] is "choiceInteraction" or "textEntryInteraction" or "orderInteraction" or "matchInteraction";
        return ParsedItem.Unsupported(item.Title, known ? InteropCodes.ParseError : InteropCodes.TypeNotSupported);
    }

    private static (string Html, PortableImage? Image) Body(QtiItem item, Dictionary<XElement, string> blanks, Func<string, PortableImage?> image, List<string> notes)
    {
        if (item.Body is null)
        {
            return (string.Empty, null);
        }

        var images = QtiItem.Descendants(item.Body, "img").ToList();
        var first = images.Select(i => (string?)i.Attribute("src")).FirstOrDefault(s => !string.IsNullOrWhiteSpace(s));
        var picture = first is null ? null : image(first);
        if (images.Count > 1)
        {
            notes.Add(InteropCodes.ExtraImagesDropped);
        }

        if (first is not null && picture is not null)
        {
            picture = picture with { AltText = (string?)images[0].Attribute("alt") };
        }
        else if (images.Count > 0)
        {
            notes.Add(InteropCodes.ImageMissing);
        }

        var html = QtiMarkup.InnerHtml(item.Body, e => e.Name.LocalName switch
        {
            "img" => string.Empty,
            "textEntryInteraction" => $"[[{blanks[e]}]]",
            "prompt" => QtiMarkup.InnerHtml(e, _ => null),
            _ when Feedback.Contains(e.Name.LocalName, StringComparer.Ordinal) => string.Empty,
            _ when e.Name.LocalName.EndsWith(Interaction, StringComparison.Ordinal) => Prompt(e),
            _ => null,
        });
        return (html, picture);
    }

    /// <summary>An interaction's prompt stays in the text; its choices are read separately.</summary>
    private static string Prompt(XElement interaction) =>
        QtiItem.Child(interaction, "prompt") is { } prompt ? "<p>" + QtiMarkup.InnerHtml(prompt, _ => null) + "</p>" : string.Empty;

    private static PortableQuestion? Choice(QtiItem item, XElement interaction, PortableQuestion common, List<string> notes)
    {
        var response = item.Response(interaction);
        var correct = QtiItem.Correct(response).ToHashSet(StringComparer.Ordinal);
        var choices = QtiItem.Descendants(interaction, "simpleChoice").ToList();
        var ids = choices.Select(c => ((string?)c.Attribute("identifier") ?? string.Empty).ToUpperInvariant()).ToList();
        var single = !string.Equals((string?)response?.Attribute("cardinality"), "multiple", StringComparison.Ordinal);
        if (correct.Count == 0 || choices.Count < 2)
        {
            return null;
        }

        if (single && choices.Count == 2 && ids.Contains("TRUE") && ids.Contains("FALSE"))
        {
            var value = correct.Any(c => string.Equals(c, "TRUE", StringComparison.OrdinalIgnoreCase));
            return common with { Type = QuestionType.TrueFalse, AnswerKey = new TrueFalseKey(value) };
        }

        var options = choices.Select(c => new OptionDraft(Option(c, notes), correct.Contains((string?)c.Attribute("identifier") ?? string.Empty))).ToList();
        return common with
        {
            Type = single ? QuestionType.SingleChoice : QuestionType.MultipleChoice,
            Options = options,
            AnswerKey = new ChoiceKey(AllOrNothing: !single),
        };
    }

    private static PortableQuestion? TextEntry(QtiItem item, List<XElement> interactions, PortableQuestion common)
    {
        var blanks = new List<BlankKey>();
        var caseSensitive = false;
        foreach (var (interaction, index) in interactions.Select((x, i) => (x, i)))
        {
            var response = item.Response(interaction);
            var (mapped, sensitive) = QtiItem.Mapped(response);
            var accepted = QtiItem.Correct(response).Concat(mapped).Where(a => a.Length > 0).Distinct(StringComparer.Ordinal).ToList();
            if (accepted.Count == 0)
            {
                return null;
            }

            caseSensitive |= sensitive;
            blanks.Add(new BlankKey($"b{index + 1}", accepted));
        }

        var plain = RichText.ToPlainText(common.Text);
        if (blanks.Count > 1 || !plain.EndsWith("[[b1]]", StringComparison.Ordinal))
        {
            return common with { Type = QuestionType.FillInTheBlanks, AnswerKey = new FillInTheBlanksKey(blanks, caseSensitive) };
        }

        var text = common.Text.Replace("<p>[[b1]]</p>", string.Empty, StringComparison.Ordinal).Replace("[[b1]]", string.Empty, StringComparison.Ordinal).Trim();
        var baseType = (string?)item.Response(interactions[0])?.Attribute("baseType");
        if (baseType is "float" or "integer"
            && decimal.TryParse(blanks[0].Accepted[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var value))
        {
            return common with { Type = QuestionType.Numeric, Text = text, AnswerKey = new NumericKey(value, item.Tolerance()) };
        }

        return common with { Type = QuestionType.ShortAnswer, Text = text, AnswerKey = new ShortAnswerKey(blanks[0].Accepted, caseSensitive) };
    }

    private static PortableQuestion? Order(QtiItem item, XElement interaction, PortableQuestion common, List<string> notes)
    {
        var choices = QtiItem.Descendants(interaction, "simpleChoice")
            .ToDictionary(c => (string?)c.Attribute("identifier") ?? string.Empty, StringComparer.Ordinal);
        var order = QtiItem.Correct(item.Response(interaction));
        if (order.Count < 2 || !order.TrueForAll(choices.ContainsKey))
        {
            return null;
        }

        var options = order.Select(id => new OptionDraft(Option(choices[id], notes), IsCorrect: false)).ToList();
        return common with { Type = QuestionType.Ordering, Options = options, AnswerKey = new ChoiceKey() };
    }

    private static PortableQuestion? Match(QtiItem item, XElement interaction, PortableQuestion common, List<string> notes)
    {
        var sets = QtiItem.Children(interaction, "simpleMatchSet").ToList();
        if (sets.Count != 2)
        {
            return null;
        }

        static Dictionary<string, string> Texts(XElement set) => QtiItem.Children(set, "simpleAssociableChoice")
            .ToDictionary(c => (string?)c.Attribute("identifier") ?? string.Empty, c => RichText.ToPlainText(QtiMarkup.InnerHtml(c, _ => null)), StringComparer.Ordinal);
        var left = Texts(sets[0]);
        var right = Texts(sets[1]);
        var pairs = new List<MatchingPair>();
        foreach (var value in QtiItem.Correct(item.Response(interaction)))
        {
            var ids = value.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (ids.Length == 2 && left.TryGetValue(ids[0], out var l) && right.TryGetValue(ids[1], out var r))
            {
                pairs.Add(new MatchingPair($"p{pairs.Count + 1}", l, r));
            }
        }

        if (right.Count > pairs.Count)
        {
            notes.Add(InteropCodes.DistractorsDropped);
        }

        return pairs.Count == 0 ? null : common with { Type = QuestionType.Matching, AnswerKey = new MatchingKey(pairs) };
    }

    private static string Option(XElement choice, List<string> notes)
    {
        var html = QtiMarkup.InnerHtml(choice, e => Feedback.Contains(e.Name.LocalName, StringComparer.Ordinal) ? string.Empty : null);
        if (RichText.Images(html).Count == 0)
        {
            return html;
        }

        notes.Add(InteropCodes.ImagesInOptionsDropped);
        return RichText.WithoutImages(html);
    }
}
