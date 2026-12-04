using System.Globalization;
using System.Xml.Linq;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Interop.Qti;

/// <summary>Writes one question as a QTI 2.1 <c>assessmentItem</c> (standard response processing templates where possible).</summary>
internal static class QtiWriter
{
    #pragma warning disable S5332 // XML namespace and template URIs are identifiers, never fetched
    private const string Templates = "http://www.imsglobal.org/question/qti_v2p1/rptemplates/";
    #pragma warning restore S5332
    #pragma warning disable S5332 // XML namespace and template URIs are identifiers, never fetched
    private static readonly XNamespace Xsi = "http://www.w3.org/2001/XMLSchema-instance";
    #pragma warning restore S5332
    private static readonly XNamespace Ns = QtiMarkup.Ns;

    public static XDocument Item(PortableQuestion q, string identifier, string? imageHref)
    {
        ArgumentNullException.ThrowIfNull(q);
        var parts = Parts(q);
        var root = new XElement(Ns + "assessmentItem",
            new XAttribute(XNamespace.Xmlns + "xsi", Xsi),
            new XAttribute(Xsi + "schemaLocation", $"{Ns.NamespaceName} http://www.imsglobal.org/xsd/qti/qtiv2p1/imsqti_v2p1.xsd"),
            new XAttribute("identifier", identifier),
            new XAttribute("title", Title(q)),
            new XAttribute("adaptive", "false"),
            new XAttribute("timeDependent", "false"),
            parts.Responses,
            Outcome("SCORE", 0),
            Outcome("MAXSCORE", q.Points));

        var body = new XElement(Ns + "itemBody", parts.Text);
        if (imageHref is not null)
        {
            body.Add(new XElement(Ns + "p", new XElement(Ns + "img", new XAttribute("src", imageHref), new XAttribute("alt", q.Image?.AltText ?? string.Empty))));
        }

        body.Add(parts.Interaction);
        root.Add(body);
        if (parts.Processing is not null)
        {
            root.Add(parts.Processing);
        }

        return new XDocument(new XDeclaration("1.0", "UTF-8", null), root);
    }

    private static (IEnumerable<XElement> Responses, XElement Text, XElement? Interaction, XElement? Processing) Parts(PortableQuestion q) =>
        (q.Type, q.AnswerKey) switch
        {
            (QuestionType.SingleChoice or QuestionType.MultipleChoice, _) => Choice(q),
            (QuestionType.TrueFalse, TrueFalseKey key) => TrueFalse(q, key),
            (QuestionType.ShortAnswer, ShortAnswerKey key) => Entry(q, "string", key.Accepted, key.CaseSensitive),
            (QuestionType.Numeric, NumericKey key) => Numeric(q, key),
            (QuestionType.FillInTheBlanks, FillInTheBlanksKey key) => Blanks(q, key),
            (QuestionType.Matching, MatchingKey key) => Matching(q, key),
            (QuestionType.Ordering, _) => Ordering(q),
            _ => Essay(q),
        };

    private static (IEnumerable<XElement>, XElement, XElement?, XElement?) Choice(PortableQuestion q)
    {
        var options = q.Options ?? [];
        var single = q.Type == QuestionType.SingleChoice;
        var ids = options.Select((_, i) => $"C{i + 1}").ToList();
        var response = Response("RESPONSE", single ? "single" : "multiple", "identifier",
            options.Select((o, i) => (o, ids[i])).Where(x => x.o.IsCorrect).Select(x => x.Item2));
        var interaction = new XElement(Ns + "choiceInteraction",
            new XAttribute("responseIdentifier", "RESPONSE"), new XAttribute("shuffle", "true"), new XAttribute("maxChoices", single ? "1" : "0"),
            options.Select((o, i) => Simple("simpleChoice", ids[i], o.Text)));
        return ([response], QtiMarkup.Div(q.Text), interaction, Template("match_correct"));
    }

    private static (IEnumerable<XElement>, XElement, XElement?, XElement?) TrueFalse(PortableQuestion q, TrueFalseKey key)
    {
        var response = Response("RESPONSE", "single", "identifier", [key.Value ? "TRUE" : "FALSE"]);
        var interaction = new XElement(Ns + "choiceInteraction",
            new XAttribute("responseIdentifier", "RESPONSE"), new XAttribute("shuffle", "false"), new XAttribute("maxChoices", "1"),
            Simple("simpleChoice", "TRUE", "True"), Simple("simpleChoice", "FALSE", "False"));
        return ([response], QtiMarkup.Div(q.Text), interaction, Template("match_correct"));
    }

    private static (IEnumerable<XElement>, XElement, XElement?, XElement?) Entry(PortableQuestion q, string baseType, IReadOnlyList<string> accepted, bool caseSensitive)
    {
        var response = Response("RESPONSE", "single", baseType, accepted.Take(1));
        response.Add(Mapping(accepted, q.Points, caseSensitive));
        var interaction = new XElement(Ns + "p", new XElement(Ns + "textEntryInteraction",
            new XAttribute("responseIdentifier", "RESPONSE"), new XAttribute("expectedLength", "20")));
        return ([response], QtiMarkup.Div(q.Text), interaction, Template("map_response"));
    }

    private static (IEnumerable<XElement>, XElement, XElement?, XElement?) Numeric(PortableQuestion q, NumericKey key)
    {
        var value = key.Value.ToString(CultureInfo.InvariantCulture);
        var tolerance = key.Tolerance.ToString(CultureInfo.InvariantCulture);
        var response = Response("RESPONSE", "single", "float", [value]);
        var interaction = new XElement(Ns + "p", new XElement(Ns + "textEntryInteraction",
            new XAttribute("responseIdentifier", "RESPONSE"), new XAttribute("expectedLength", "12")));
        var processing = new XElement(Ns + "responseProcessing",
            new XElement(Ns + "responseCondition",
                new XElement(Ns + "responseIf",
                    new XElement(Ns + "equal", new XAttribute("toleranceMode", "absolute"), new XAttribute("tolerance", $"{tolerance} {tolerance}"),
                        new XElement(Ns + "variable", new XAttribute("identifier", "RESPONSE")),
                        new XElement(Ns + "correct", new XAttribute("identifier", "RESPONSE"))),
                    new XElement(Ns + "setOutcomeValue", new XAttribute("identifier", "SCORE"),
                        new XElement(Ns + "variable", new XAttribute("identifier", "MAXSCORE"))))));
        return ([response], QtiMarkup.Div(q.Text), interaction, processing);
    }

    private static (IEnumerable<XElement>, XElement, XElement?, XElement?) Blanks(PortableQuestion q, FillInTheBlanksKey key)
    {
        var share = q.Points / Math.Max(1, key.Blanks.Count);
        var responses = key.Blanks.Select(b =>
        {
            var response = Response($"RESPONSE_{b.Id}", "single", "string", b.Accepted.Take(1));
            response.Add(Mapping(b.Accepted, share, key.CaseSensitive));
            return response;
        }).ToList();
        var text = QtiMarkup.Div(q.Text, xhtml => key.Blanks.Aggregate(xhtml, (current, b) => current.Replace(
            $"[[{b.Id}]]", $"<textEntryInteraction responseIdentifier=\"RESPONSE_{b.Id}\" expectedLength=\"15\"/>", StringComparison.Ordinal)));
        var processing = new XElement(Ns + "responseProcessing",
            new XElement(Ns + "setOutcomeValue", new XAttribute("identifier", "SCORE"),
                new XElement(Ns + "sum", key.Blanks.Select(b => new XElement(Ns + "mapResponse", new XAttribute("identifier", $"RESPONSE_{b.Id}"))))));
        return (responses, text, null, processing);
    }

    private static (IEnumerable<XElement>, XElement, XElement?, XElement?) Matching(PortableQuestion q, MatchingKey key)
    {
        var pairs = key.Pairs;
        var response = Response("RESPONSE", "multiple", "directedPair", pairs.Select((_, i) => $"L{i + 1} R{i + 1}"));
        var interaction = new XElement(Ns + "matchInteraction",
            new XAttribute("responseIdentifier", "RESPONSE"), new XAttribute("shuffle", "true"), new XAttribute("maxAssociations", pairs.Count),
            new XElement(Ns + "simpleMatchSet", pairs.Select((p, i) => Associable($"L{i + 1}", p.Left))),
            new XElement(Ns + "simpleMatchSet", pairs.Select((p, i) => Associable($"R{i + 1}", p.Right))));
        return ([response], QtiMarkup.Div(q.Text), interaction, Template("match_correct"));
    }

    private static (IEnumerable<XElement>, XElement, XElement?, XElement?) Ordering(PortableQuestion q)
    {
        var options = q.Options ?? [];
        var ids = options.Select((_, i) => $"C{i + 1}").ToList();
        var response = Response("RESPONSE", "ordered", "identifier", ids);
        var interaction = new XElement(Ns + "orderInteraction",
            new XAttribute("responseIdentifier", "RESPONSE"), new XAttribute("shuffle", "true"),
            options.Select((o, i) => Simple("simpleChoice", ids[i], o.Text)));
        return ([response], QtiMarkup.Div(q.Text), interaction, Template("match_correct"));
    }

    private static (IEnumerable<XElement>, XElement, XElement?, XElement?) Essay(PortableQuestion q)
    {
        var words = q.AnswerKey is EssayKey essay ? essay.MaxWords : 500;
        var response = new XElement(Ns + "responseDeclaration",
            new XAttribute("identifier", "RESPONSE"), new XAttribute("cardinality", "single"), new XAttribute("baseType", "string"));
        var interaction = new XElement(Ns + "extendedTextInteraction",
            new XAttribute("responseIdentifier", "RESPONSE"), new XAttribute("expectedLength", words * 7));
        return ([response], QtiMarkup.Div(q.Text), interaction, null);
    }

    private static XElement Response(string identifier, string cardinality, string baseType, IEnumerable<string> correct)
    {
        var values = correct.Select(v => new XElement(Ns + "value", v)).ToList();
        return new XElement(Ns + "responseDeclaration",
            new XAttribute("identifier", identifier), new XAttribute("cardinality", cardinality), new XAttribute("baseType", baseType),
            values.Count == 0 ? null : new XElement(Ns + "correctResponse", values));
    }

    private static XElement Mapping(IEnumerable<string> accepted, decimal points, bool caseSensitive) =>
        new(Ns + "mapping", new XAttribute("defaultValue", "0"),
            accepted.Select(a => new XElement(Ns + "mapEntry", new XAttribute("mapKey", a),
                new XAttribute("mappedValue", points.ToString(CultureInfo.InvariantCulture)),
                new XAttribute("caseSensitive", caseSensitive ? "true" : "false"))));

    private static XElement Outcome(string identifier, decimal value) =>
        new(Ns + "outcomeDeclaration", new XAttribute("identifier", identifier), new XAttribute("cardinality", "single"), new XAttribute("baseType", "float"),
            new XElement(Ns + "defaultValue", new XElement(Ns + "value", value.ToString(CultureInfo.InvariantCulture))));

    private static XElement Simple(string name, string identifier, string html)
    {
        var element = new XElement(Ns + name, new XAttribute("identifier", identifier));
        element.Add(QtiMarkup.Div(html).Nodes());
        return element;
    }

    private static XElement Associable(string identifier, string text) =>
        new(Ns + "simpleAssociableChoice", new XAttribute("identifier", identifier), new XAttribute("matchMax", "1"), text);

    private static XElement Template(string name) => new(Ns + "responseProcessing", new XAttribute("template", Templates + name));

    private static string Title(PortableQuestion q)
    {
        if (!string.IsNullOrWhiteSpace(q.Title))
        {
            return q.Title.Trim();
        }

        var plain = RichText.ToPlainText(q.Text).Replace('\n', ' ');
        return plain[..Math.Min(plain.Length, 60)];
    }
}
