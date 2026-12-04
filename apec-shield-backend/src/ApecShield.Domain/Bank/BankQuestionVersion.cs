using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Domain.Bank;

/// <summary>
/// An immutable snapshot of a bank question. Editing a bank question adds version N+1; existing versions never
/// change (the database blocks updates and deletes), so tests and attempts that reference a version keep
/// exactly what students saw.
/// </summary>
public sealed class BankQuestionVersion : Entity
{
    private BankQuestionVersion()
    {
        Text = string.Empty;
        Options = [];
    }

    public Guid BankQuestionId { get; private set; }

    public int VersionNo { get; private set; }

    public QuestionType Type { get; private set; }

    public string Text { get; private set; }

    public decimal Points { get; private set; }

    public Difficulty Difficulty { get; private set; }

    public IReadOnlyList<OptionDraft> Options { get; private set; }

    public AnswerKey? AnswerKey { get; private set; }

    public string? Explanation { get; private set; }

    public Guid? ImageFileId { get; private set; }

    public string? ImageAltText { get; private set; }

    public QuestionSource Source { get; private set; }

    public decimal? AiConfidence { get; private set; }

    public int? TimeLimitSeconds { get; private set; }

    public Guid CreatedByUserId { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>The content of this version, e.g. to copy it into a test.</summary>
    public QuestionContent ToContent() => new(
        Type, Text, Points, Difficulty, Options.ToList(), AnswerKey, Explanation, ImageFileId, ImageAltText, Source, AiConfidence,
        TimeLimitSeconds);

    /// <summary>Whether <paramref name="content"/> would produce an identical snapshot (so no new version is needed).</summary>
    public bool HasSameContent(QuestionContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        return string.Equals(DomainJson.Serialize(Comparable(ToContent())), DomainJson.Serialize(Comparable(content)),
            StringComparison.Ordinal);
    }

    /// <summary>Validates like a publishable test question: bank questions are always complete.</summary>
    internal static BankQuestionVersion Create(Guid bankQuestionId, int versionNo, QuestionContent content, Guid authorId,
        DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(content);
        var probe = Question.Create(content, 0);
        var problem = probe.Validate();
        Guard.That(problem is null, problem ?? string.Empty, "The question is incomplete.");

        return new BankQuestionVersion
        {
            Id = Guid.CreateVersion7(),
            BankQuestionId = bankQuestionId,
            VersionNo = versionNo,
            Type = probe.Type,
            Text = probe.Text,
            Points = probe.Points,
            Difficulty = probe.Difficulty,
            Options = probe.Options.OrderBy(o => o.OrderIndex).Select(o => new OptionDraft(o.Text, o.IsCorrect)).ToList(),
            AnswerKey = probe.AnswerKey,
            Explanation = probe.Explanation,
            ImageFileId = probe.ImageFileId,
            ImageAltText = probe.ImageAltText,
            Source = probe.Source,
            AiConfidence = probe.AiConfidence,
            TimeLimitSeconds = probe.TimeLimitSeconds,
            CreatedByUserId = Guard.NotEmpty(authorId, "BANK_AUTHOR_REQUIRED"),
            CreatedAt = now,
        };
    }

    /// <summary>The fields that make up a version (source and confidence are provenance, not content).</summary>
    private static object Comparable(QuestionContent c) => new
    {
        c.Type, Text = c.Text.Trim(), c.Points, c.Difficulty, Options = c.Options ?? [], c.AnswerKey,
        Explanation = string.IsNullOrWhiteSpace(c.Explanation) ? null : c.Explanation.Trim(), c.ImageFileId,
        ImageAltText = string.IsNullOrWhiteSpace(c.ImageAltText) ? null : c.ImageAltText.Trim(), c.TimeLimitSeconds,
    };
}
