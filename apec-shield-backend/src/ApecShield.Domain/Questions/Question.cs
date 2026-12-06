using System.Security.Cryptography;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions.Calculated;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Domain.Questions;

/// <summary>A question of a test. Edited only through <see cref="Tests.Test"/> while the test is a draft.</summary>
public sealed class Question : Entity, IAuditable
{
    private readonly List<QuestionOption> _options = [];

    public const int MinTimeLimitSeconds = 10;
    public const int MaxTimeLimitSeconds = 3600;

    private Question()
    {
        Text = string.Empty;
    }

    public Guid TestId { get; private set; }

    public QuestionType Type { get; private set; }

    /// <summary>Sanitized rich text (sanitization happens in the application layer before it reaches here).</summary>
    public string Text { get; private set; }

    public Guid? ImageFileId { get; private set; }

    public string? ImageAltText { get; private set; }

    public decimal Points { get; private set; }

    public int OrderIndex { get; private set; }

    public Difficulty Difficulty { get; private set; }

    public string? Explanation { get; private set; }

    public AnswerKey? AnswerKey { get; private set; }

    public QuestionSource Source { get; private set; }

    /// <summary>0–1 confidence reported by the AI import, when <see cref="Source"/> is AiImport.</summary>
    public decimal? AiConfidence { get; private set; }

    /// <summary>The bank question this one was copied from (kept when the copy is edited locally).</summary>
    public Guid? BankQuestionId { get; private set; }

    /// <summary>The immutable bank version this question is an exact copy of; <c>null</c> once edited locally.</summary>
    public Guid? BankQuestionVersionId { get; private set; }

    public int? BankVersionNo { get; private set; }

    /// <summary>Set for the hidden pool questions of a draw rule (frozen at publish); <c>null</c> for fixed questions.</summary>
    public Guid? DrawRuleId { get; private set; }

    /// <summary>Per-question time limit (F06, 10–3600 s); applies only in a test with linear navigation.</summary>
    public int? TimeLimitSeconds { get; private set; }

    public DateTimeOffset CreatedAt { get; set; }

    public DateTimeOffset? UpdatedAt { get; set; }

    public byte[] RowVersion { get; private set; } = [];

    public IReadOnlyList<QuestionOption> Options => _options.AsReadOnly();

    internal static Question Create(QuestionContent content, int orderIndex)
    {
        var question = new Question { OrderIndex = orderIndex };
        question.Apply(content);
        return question;
    }

    internal static Question CreateFromBank(QuestionContent content, int orderIndex, BankVersionRef version, Guid? drawRuleId = null)
    {
        ArgumentNullException.ThrowIfNull(version);
        var question = Create(content, orderIndex);
        question.LinkTo(version);
        question.DrawRuleId = drawRuleId;
        return question;
    }

    /// <summary>A local edit: the question no longer equals its bank version, but remembers the bank question.</summary>
    internal void Update(QuestionContent content)
    {
        Apply(content);
        BankQuestionVersionId = null;
        BankVersionNo = null;
    }

    /// <summary>Replaces the content with a (newer) version of the same bank question.</summary>
    internal void ReplaceFromBank(QuestionContent content, BankVersionRef version)
    {
        ArgumentNullException.ThrowIfNull(version);
        Guard.That(BankQuestionId == version.BankQuestionId, "QUESTION_NOT_FROM_THIS_BANK_QUESTION");
        Apply(content);
        LinkTo(version);
    }

    /// <summary>The question was just saved to the bank unchanged: it now equals that version.</summary>
    internal void LinkToBank(BankVersionRef version)
    {
        ArgumentNullException.ThrowIfNull(version);
        LinkTo(version);
    }

    private void LinkTo(BankVersionRef version)
    {
        BankQuestionId = version.BankQuestionId;
        BankQuestionVersionId = version.VersionId;
        BankVersionNo = version.VersionNo;
    }

    internal void MoveTo(int orderIndex) => OrderIndex = orderIndex;

    /// <summary>Returns the first problem that prevents publishing, or <c>null</c> when the question is valid.</summary>
    public string? Validate()
    {
        if (!QuestionImageRules.HasUsableAltText(ImageFileId, ImageAltText))
        {
            return QuestionImageRules.AltTextRequiredCode;
        }

        if (QuestionTypeRules.UsesOptions(Type))
        {
            if (_options.Count < 2)
            {
                return "QUESTION_OPTIONS_TOO_FEW";
            }

            var correct = _options.Count(o => o.IsCorrect);
            if (Type == QuestionType.SingleChoice && correct != 1)
            {
                return "QUESTION_SINGLE_CHOICE_NEEDS_ONE_CORRECT";
            }

            if (Type == QuestionType.MultipleChoice && correct < 1)
            {
                return "QUESTION_NO_CORRECT_OPTION";
            }
        }
        else if (AnswerKey is null)
        {
            return "QUESTION_ANSWER_KEY_REQUIRED";
        }

        return AnswerKey?.Validate(Type) ?? StabilityProblem();
    }

    /// <summary>A calculated formula must give a finite answer for <see cref="CalculatedSampler.PublishSamples"/> random draws.</summary>
    private string? StabilityProblem() =>
        AnswerKey is CalculatedKey key
            ? CalculatedSampler.StabilityProblem(key, CalculatedSampler.PublishSamples, RandomNumberGenerator.GetInt32)
            : null;

    private void Apply(QuestionContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Guard.That(content.Points is > 0 and <= 1000, "QUESTION_POINTS_INVALID");
        Guard.That(content.ImageFileId is null || !string.IsNullOrWhiteSpace(content.ImageAltText),
            "QUESTION_IMAGE_ALT_REQUIRED", "Images require alternative text.");
        Guard.That(content.AiConfidence is null or (>= 0 and <= 1), "QUESTION_AI_CONFIDENCE_INVALID");
        Guard.That(content.TimeLimitSeconds is null or (>= MinTimeLimitSeconds and <= MaxTimeLimitSeconds), "QUESTION_TIME_LIMIT_INVALID",
            $"A question time limit is {MinTimeLimitSeconds}–{MaxTimeLimitSeconds} seconds.");

        var options = content.Options ?? [];
        Guard.That(QuestionTypeRules.UsesOptions(content.Type) || options.Count == 0, "QUESTION_OPTIONS_NOT_ALLOWED");
        Guard.That(options.Count <= DomainLimits.MaxOptions, "QUESTION_OPTIONS_TOO_MANY");

        if (content.AnswerKey is not null)
        {
            var keyError = content.AnswerKey.Validate(content.Type);
            Guard.That(keyError is null, keyError ?? string.Empty);
        }

        Type = content.Type;
        Text = Guard.NotBlank(content.Text, "QUESTION_TEXT_INVALID", DomainLimits.QuestionText);
        ImageFileId = content.ImageFileId;
        ImageAltText = Guard.Optional(content.ImageAltText, "QUESTION_IMAGE_ALT_INVALID", DomainLimits.AltText);
        Points = content.Points;
        Difficulty = content.Difficulty;
        Explanation = Guard.Optional(content.Explanation, "QUESTION_EXPLANATION_INVALID", DomainLimits.Explanation);
        AnswerKey = content.AnswerKey;
        Source = content.Source;
        AiConfidence = content.AiConfidence;
        TimeLimitSeconds = content.TimeLimitSeconds;

        _options.Clear();
        for (var i = 0; i < options.Count; i++)
        {
            _options.Add(QuestionOption.Create(options[i].Text, options[i].IsCorrect, i));
        }
    }
}
