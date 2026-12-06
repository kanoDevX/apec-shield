using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Interop;
using ApecShield.Application.Features.Questions;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Files;
using FluentValidation;

namespace ApecShield.Infrastructure.Interop;

/// <summary>
/// Reads an exchange file and turns every item into an <see cref="ImportCandidate"/>: points rounded to 0.5, the
/// same request validation as the editor, rich text sanitised, the domain rules checked, tags normalised.
/// Nothing is saved.
/// </summary>
internal sealed class ImportPreparer(
    IEnumerable<IQuestionFormatConverter> converters,
    IValidator<SaveQuestionRequest> validator,
    QuestionMapper mapper)
{
    public const string TagDropped = "TAG_DROPPED";

    public async Task<Result<IReadOnlyList<ImportCandidate>>> PrepareAsync(QuestionFormat format, Stream content, long length,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        if (length > InteropLimits.MaxFileBytes)
        {
            return FileTooLarge();
        }

        var bytes = await FileNames.ReadBoundedAsync(content, InteropLimits.MaxFileBytes, cancellationToken);
        if (bytes is null)
        {
            return FileTooLarge();
        }

        if (bytes.Length == 0)
        {
            return Error.Validation("FILE_EMPTY");
        }

        IReadOnlyList<ParsedItem> items;
        try
        {
            items = Converter(format).Parse(bytes);
        }
        catch (InteropFormatException ex)
        {
            return Error.Validation(ex.Code, detail: ex.Message);
        }

        if (items.Count > InteropLimits.MaxQuestions)
        {
            return Error.Validation(InteropCodes.TooManyQuestions, detail: $"At most {InteropLimits.MaxQuestions} questions per file.");
        }

        return items.Select(Prepare).ToList();
    }

    public IQuestionFormatConverter Converter(QuestionFormat format) => converters.Single(c => c.Format == format);

    private ImportCandidate Prepare(ParsedItem item, int index)
    {
        if (item.Question is not { } q)
        {
            return Rejected(index, item.Title, null, item.UnsupportedReason ?? InteropCodes.ParseError);
        }

        var notes = new List<string>(item.Notes);
        var points = Math.Round(q.Points * 2, MidpointRounding.AwayFromZero) / 2;
        if (points <= 0)
        {
            points = 0.5m;
        }

        if (points != q.Points)
        {
            notes.Add(InteropCodes.PointsRounded);
        }

        var request = new SaveQuestionRequest(q.Type, q.Text, points, q.Difficulty,
            q.Options?.Select(o => new OptionInput(o.Text, o.IsCorrect)).ToList(), q.AnswerKey, q.Explanation,
            ImageAltText: q.Image?.AltText is { Length: > 0 } alt ? alt.Trim()[..Math.Min(alt.Trim().Length, QuestionImageRules.MaxAltText)] : null,
            TimeLimitSeconds: q.TimeLimitSeconds);
        var validation = validator.Validate(request);
        if (!validation.IsValid)
        {
            return Rejected(index, item.Title, q.Type, validation.Errors[0].ErrorCode);
        }

        if (q.Image is not null && !QuestionImageRules.IsUsable(request.ImageAltText))
        {
            notes.Add(QuestionImageRules.AltTextMissingNote); // a placeholder is stored; the teacher must write the text
        }

        var content = mapper.Sanitize(request, QuestionSource.FileImport);
        if (QuestionContentRules.Problem(content) is { } problem)
        {
            return Rejected(index, item.Title, q.Type, problem);
        }

        return new ImportCandidate(index, item.Title, q.Type, content, Tags(q.Tags, notes), Path(q.CategoryPath), q.Image,
            notes.Distinct(StringComparer.Ordinal).ToList(), null);
    }

    /// <summary>Invalid tags are dropped, the rest normalised and capped at the per-question limit.</summary>
    private static List<string> Tags(IReadOnlyList<string>? tags, List<string> notes)
    {
        var result = new List<string>();
        foreach (var tag in tags ?? [])
        {
            try
            {
                var normalized = BankQuestionTag.Normalize(tag);
                if (!result.Contains(normalized, StringComparer.Ordinal))
                {
                    result.Add(normalized);
                }
            }
            catch (DomainException)
            {
                notes.Add(TagDropped);
            }
        }

        if (result.Count > DomainLimits.MaxTagsPerQuestion)
        {
            notes.Add(TagDropped);
            result.RemoveRange(DomainLimits.MaxTagsPerQuestion, result.Count - DomainLimits.MaxTagsPerQuestion);
        }

        return result;
    }

    private static List<string> Path(string? path) =>
        (path ?? string.Empty).Split('/', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(p => p[..Math.Min(p.Length, DomainLimits.CategoryName)])
            .ToList();

    private static ImportCandidate Rejected(int index, string? title, QuestionType? type, string reason) =>
        new(index, title, type, null, [], [], null, [], reason);

    private static Error FileTooLarge() =>
        Error.Validation(InteropCodes.FileTooLarge, detail: $"At most {InteropLimits.MaxFileBytes / 1024 / 1024} MB.");
}
