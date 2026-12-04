using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.Infrastructure.Interop;

/// <summary>
/// The format-neutral question every converter reads into and writes from. Texts are HTML (plain-text formats
/// encode their text); sanitising happens once, in the import service. <see cref="CategoryPath"/> uses <c>/</c>
/// between category names, relative to the import or export root.
/// </summary>
internal sealed record PortableQuestion(
    QuestionType Type,
    string Text,
    decimal Points = 1,
    Difficulty Difficulty = Difficulty.Medium,
    IReadOnlyList<OptionDraft>? Options = null,
    AnswerKey? AnswerKey = null,
    string? Explanation = null,
    IReadOnlyList<string>? Tags = null,
    string? CategoryPath = null,
    PortableImage? Image = null,
    string? Title = null,
    int? TimeLimitSeconds = null);
