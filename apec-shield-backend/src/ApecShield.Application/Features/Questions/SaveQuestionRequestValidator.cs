using ApecShield.Application.Common.Validation;
using System.Text.RegularExpressions;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using FluentValidation;

namespace ApecShield.Application.Features.Questions;

/// <summary>Type-specific rules of backend prompt 04 §3 (stricter than the domain invariants).</summary>
internal sealed partial class SaveQuestionRequestValidator : RequestValidator<SaveQuestionRequest>
{
    public const int MinOptions = 2;
    public const int MaxOptions = 10;

    public SaveQuestionRequestValidator()
    {
        RuleFor(r => r.Type).IsInEnum();
        RuleFor(r => r.Text).NotEmpty().MaximumLength(DomainLimits.QuestionText);
        RuleFor(r => r.Points).InclusiveBetween(0.5m, 100m)
            .Must(p => p * 2 == decimal.Truncate(p * 2)).WithErrorCode("POINTS_STEP");
        RuleFor(r => r.Difficulty).IsInEnum();
        RuleFor(r => r.Explanation).MaximumLength(DomainLimits.Explanation);
        // Spec §14 #13: an image needs real alternative text (5–250 characters, not the import placeholder).
        RuleFor(r => r.ImageAltText).Must(QuestionImageRules.IsUsable).WithErrorCode(QuestionImageRules.AltTextRequiredCode)
            .When(r => r.ImageFileId is not null);
        RuleFor(r => r.AiConfidence).InclusiveBetween(0, 1).When(r => r.AiConfidence is not null);
        RuleFor(r => r.TimeLimitSeconds).InclusiveBetween(Question.MinTimeLimitSeconds, Question.MaxTimeLimitSeconds)
            .When(r => r.TimeLimitSeconds is not null);

        When(r => QuestionTypeRules.UsesOptions(r.Type), () =>
        {
            RuleFor(r => r.Options).NotNull()
                .Must(o => o!.Count is >= MinOptions and <= MaxOptions).WithErrorCode("OPTIONS_COUNT");
            RuleForEach(r => r.Options).ChildRules(option =>
                option.RuleFor(o => o.Text).NotEmpty().MaximumLength(1000));
            RuleFor(r => r.Options).Must(o => o!.Count(x => x.IsCorrect) == 1).WithErrorCode("SINGLE_CHOICE_NEEDS_ONE_CORRECT")
                .When(r => r.Type == QuestionType.SingleChoice && r.Options is not null);
            RuleFor(r => r.Options).Must(o => o!.Any(x => x.IsCorrect)).WithErrorCode("NO_CORRECT_OPTION")
                .When(r => r.Type == QuestionType.MultipleChoice && r.Options is not null);
            RuleFor(r => r.AnswerKey).Must(k => k is null or ChoiceKey).WithErrorCode("KEY_TYPE_MISMATCH");
        }).Otherwise(() =>
        {
            RuleFor(r => r.Options).Must(o => o is null || o.Count == 0).WithErrorCode("OPTIONS_NOT_ALLOWED");
            RuleFor(r => r.AnswerKey).NotNull().WithErrorCode("ANSWER_KEY_REQUIRED");
        });

        // A calculated key reports its own code (e.g. FORMULA_INVALID, UNKNOWN_VARIABLE) so the editor can point at it.
        RuleFor(r => r.AnswerKey).Must((r, key) => key is null || (key is CalculatedKey && r.Type == QuestionType.Calculated) || key.Validate(r.Type) is null)
            .WithErrorCode("ANSWER_KEY_INVALID");
        CalculatedRules();

        When(r => r.AnswerKey is ShortAnswerKey, () =>
            RuleFor(r => ((ShortAnswerKey)r.AnswerKey!).Accepted).NotNull().Must(a => a.Count is >= 1 and <= 20)
                .WithName("answerKey.accepted").WithErrorCode("ACCEPTED_COUNT"));

        When(r => r.AnswerKey is NumericKey, () =>
        {
            RuleFor(r => ((NumericKey)r.AnswerKey!).Tolerance).GreaterThanOrEqualTo(0).WithName("answerKey.tolerance");
            RuleFor(r => ((NumericKey)r.AnswerKey!).Unit).MaximumLength(20).WithName("answerKey.unit");
        });

        When(r => r.AnswerKey is MatchingKey, () =>
            RuleFor(r => ((MatchingKey)r.AnswerKey!).Pairs).NotNull()
                .Must(p => p.Count is >= MinOptions and <= MaxOptions).WithErrorCode("PAIRS_COUNT")
                .Must(p => p.Select(x => x.Left.Trim()).Distinct(StringComparer.OrdinalIgnoreCase).Count() == p.Count)
                .WithErrorCode("PAIR_LEFT_DUPLICATE")
                .WithName("answerKey.pairs"));

        When(r => r.AnswerKey is EssayKey, () =>
            RuleFor(r => ((EssayKey)r.AnswerKey!).MaxWords).InclusiveBetween(10, 2000).WithName("answerKey.maxWords"));

        When(r => r.Type == QuestionType.FillInTheBlanks && r.AnswerKey is FillInTheBlanksKey, () =>
            RuleFor(r => r).Must(BlanksMatchText).WithName("answerKey.blanks").WithErrorCode("BLANKS_MISMATCH"));
    }

    private void CalculatedRules() =>
        RuleFor(r => r.AnswerKey).Custom((key, context) =>
        {
            if (key is CalculatedKey calculated)
            {
                CalculatedKeyFailure.Report(calculated, context, "answerKey");
            }
        }).When(r => r.Type == QuestionType.Calculated);

    /// <summary>Every <c>[[id]]</c> placeholder in the text has a key, and every key has a placeholder.</summary>
    public static bool BlanksMatchText(SaveQuestionRequest request)
    {
        var key = (FillInTheBlanksKey)request.AnswerKey!;
        var inText = BlankPlaceholder().Matches(request.Text ?? string.Empty).Select(m => m.Groups["id"].Value).ToList();
        var inKey = key.Blanks?.Select(b => b.Id).ToList() ?? [];
        return inText.Count > 0
            && inText.Count == inText.Distinct(StringComparer.Ordinal).Count()
            && new HashSet<string>(inText, StringComparer.Ordinal).SetEquals(inKey);
    }

    [GeneratedRegex(@"\[\[(?<id>[A-Za-z0-9_-]{1,20})\]\]", RegexOptions.ExplicitCapture | RegexOptions.CultureInvariant, 1000)]
    private static partial Regex BlankPlaceholder();
}
