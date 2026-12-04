using System.Text;
using System.Text.Json;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Interop;

namespace ApecShield.UnitTests.Interop;

/// <summary>Questions of every type in the canonical form an import produces (plain text encoded as HTML), Cyrillic included.</summary>
internal static class InteropSamples
{
    /// <summary>1×1 PNG.</summary>
    public const string PngBase64 = "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==";

    public static PortableQuestion Single => new(
        QuestionType.SingleChoice,
        RichText.FromPlain("Какая плотность у пресной воды? Спецсимволы: ~ = # { } \\ и двоеточие"),
        2.5m,
        Difficulty.Hard,
        [new OptionDraft(RichText.FromPlain("1000 кг/м3"), true), new OptionDraft(RichText.FromPlain("500"), false),
            new OptionDraft(RichText.FromPlain("Зависит от: температуры & давления"), false)],
        new ChoiceKey(),
        RichText.FromPlain("При 4 °C — ровно 1000."),
        ["бурение", "физика"],
        "Бурение/Скважины",
        Title: "Плотность воды");

    public static PortableQuestion Multiple => new(
        QuestionType.MultipleChoice,
        RichText.FromPlain("Выберите жидкости"),
        Options: [new OptionDraft(RichText.FromPlain("Нефть"), true), new OptionDraft(RichText.FromPlain("Песок"), false),
            new OptionDraft(RichText.FromPlain("Вода"), true)],
        AnswerKey: new ChoiceKey(AllOrNothing: true));

    public static PortableQuestion TrueFalse => new(QuestionType.TrueFalse, RichText.FromPlain("Нефть тяжелее воды."), AnswerKey: new TrueFalseKey(false));

    public static PortableQuestion ShortAnswer => new(
        QuestionType.ShortAnswer,
        RichText.FromPlain("Как называется породоразрушающий инструмент?"),
        AnswerKey: new ShortAnswerKey(["долото", "Долото PDC"], CaseSensitive: true, TreatYoAsYe: false));

    public static PortableQuestion Numeric => new(
        QuestionType.Numeric, RichText.FromPlain("Глубина скважины в метрах?"), 3, AnswerKey: new NumericKey(1500.5m, 0.5m, "м"));

    public static PortableQuestion Matching => new(
        QuestionType.Matching,
        RichText.FromPlain("Сопоставьте"),
        AnswerKey: new MatchingKey([new MatchingPair("p1", "Долото", "Разрушение породы"), new MatchingPair("p2", "Насос", "Циркуляция"),
            new MatchingPair("p3", "Превентор", "Герметизация устья")]));

    public static PortableQuestion Essay => new(
        QuestionType.Essay, RichText.FromPlain("Опишите цикл бурения."), 5, Difficulty.Easy, AnswerKey: new EssayKey(300));

    public static PortableQuestion Blank => new(
        QuestionType.FillInTheBlanks,
        RichText.FromPlain("Глубина скважины [[b1]] метров"),
        AnswerKey: new FillInTheBlanksKey([new BlankKey("b1", ["3000", "3 000"])]),
        Tags: ["глубина"]);

    public static PortableQuestion Html => new(
        QuestionType.SingleChoice,
        "<p><strong>Жирный</strong> вопрос с <em>разметкой</em></p>",
        Options: [new OptionDraft("<em>да</em>", true), new OptionDraft("нет", false)],
        AnswerKey: new ChoiceKey());

    public static PortableQuestion Multiline => new(
        QuestionType.TrueFalse, RichText.FromPlain("Строка 1\nСтрока 2"), AnswerKey: new TrueFalseKey(true));

    public static PortableQuestion Ordering => new(
        QuestionType.Ordering,
        RichText.FromPlain("Расположите этапы"),
        Options: [new OptionDraft(RichText.FromPlain("Бурение"), false), new OptionDraft(RichText.FromPlain("Крепление"), false),
            new OptionDraft(RichText.FromPlain("Освоение"), false)],
        AnswerKey: new ChoiceKey());

    public static IReadOnlyList<PortableQuestion> AllExceptOrdering =>
        [Single, Multiple, TrueFalse, ShortAnswer, Numeric, Matching, Essay, Blank, Html, Multiline];

    public static string Json(PortableQuestion question) => JsonSerializer.Serialize(question, DomainJson.Options);

    public static ReadOnlyMemory<byte> Utf8(string text) => Encoding.UTF8.GetBytes(text);
}
