using ApecShield.Domain.Common;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Domain.Questions;

/// <summary>A question of a test. Edited only through <see cref="Tests.Test"/> while the test is a draft.</summary>
public sealed class Question : Entity, IAuditable
{
    private readonly List<QuestionOption> _options = [];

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

    internal void Update(QuestionContent content) => Apply(content);

    internal void MoveTo(int orderIndex) => OrderIndex = orderIndex;

    /// <summary>Returns the first problem that prevents publishing, or <c>null</c> when the question is valid.</summary>
    public string? Validate()
    {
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

        return AnswerKey?.Validate(Type);
    }

    private void Apply(QuestionContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        Guard.That(content.Points is > 0 and <= 1000, "QUESTION_POINTS_INVALID");
        Guard.That(content.ImageFileId is null || !string.IsNullOrWhiteSpace(content.ImageAltText),
            "QUESTION_IMAGE_ALT_REQUIRED", "Images require alternative text.");
        Guard.That(content.AiConfidence is null or (>= 0 and <= 1), "QUESTION_AI_CONFIDENCE_INVALID");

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

        _options.Clear();
        for (var i = 0; i < options.Count; i++)
        {
            _options.Add(QuestionOption.Create(options[i].Text, options[i].IsCorrect, i));
        }
    }
}
