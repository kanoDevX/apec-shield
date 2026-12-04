using System.Text.RegularExpressions;
using ApecShield.Application.Features.Interop;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Interop.Aiken;

/// <summary>
/// Aiken (import only): question lines, options <c>A.</c> / <c>A)</c>, then <c>ANSWER: A</c>. A comma-separated
/// answer (<c>ANSWER: A, C</c>, a common extension) gives a multiple-choice question.
/// </summary>
internal sealed partial class AikenConverter : IQuestionFormatConverter
{
    public QuestionFormat Format => QuestionFormat.Aiken;

    public bool CanExport => false;

    public string ContentType => "text/plain; charset=utf-8";

    public string FileExtension => ".txt";

    public IReadOnlyList<ParsedItem> Parse(ReadOnlyMemory<byte> file)
    {
        var items = new List<ParsedItem>();
        var question = new List<string>();
        var options = new List<(char Letter, string Text)>();
        foreach (var raw in RichText.Decode(file.Span).Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n'))
        {
            var line = raw.Trim();
            var answer = AnswerLine().Match(line);
            var option = OptionLine().Match(line);
            if (answer.Success)
            {
                items.Add(Item(question, options, answer.Groups["letters"].Value));
                question.Clear();
                options.Clear();
            }
            else if (option.Success && question.Count > 0)
            {
                options.Add((char.ToUpperInvariant(option.Groups["letter"].Value[0]), option.Groups["text"].Value.Trim()));
            }
            else if (line.Length > 0 && options.Count == 0)
            {
                question.Add(line);
            }
            else if (line.Length > 0)
            {
                // Text after the options that is not an ANSWER line: the block is malformed.
                items.Add(ParsedItem.Unsupported(Title(question), InteropCodes.ParseError));
                question.Clear();
                options.Clear();
            }
        }

        if (question.Count > 0)
        {
            items.Add(ParsedItem.Unsupported(Title(question), InteropCodes.ParseError));
        }

        return items;
    }

    public ExportResult Export(IReadOnlyList<PortableQuestion> questions) =>
        throw new InteropFormatException(InteropCodes.ExportNotSupported, "Aiken is an import-only format.");

    private static ParsedItem Item(List<string> question, List<(char Letter, string Text)> options, string letters)
    {
        var correct = letters.Split([',', ' ', ';'], StringSplitOptions.RemoveEmptyEntries)
            .Select(l => char.ToUpperInvariant(l[0])).ToHashSet();
        if (question.Count == 0 || options.Count < 2 || correct.Count == 0 || !correct.All(c => options.Exists(o => o.Letter == c)))
        {
            return ParsedItem.Unsupported(Title(question), InteropCodes.ParseError);
        }

        var drafts = options.Select(o => new OptionDraft(RichText.FromPlain(o.Text), correct.Contains(o.Letter))).ToList();
        var type = correct.Count == 1 ? QuestionType.SingleChoice : QuestionType.MultipleChoice;
        return ParsedItem.Converted(new PortableQuestion(type, RichText.FromPlain(string.Join('\n', question)),
            Options: drafts, AnswerKey: new ChoiceKey()));
    }

    private static string? Title(List<string> question) =>
        question.Count == 0 ? null : question[0][..Math.Min(question[0].Length, 60)];

    [GeneratedRegex(@"^ANSWER\s*:\s*(?<letters>[A-Za-z](\s*[,; ]\s*[A-Za-z])*)\s*$", RegexOptions.IgnoreCase | RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex AnswerLine();

    [GeneratedRegex(@"^(?<letter>[A-Za-z])[.)]\s+(?<text>\S.*)$", RegexOptions.ExplicitCapture, 1000)]
    private static partial Regex OptionLine();
}
