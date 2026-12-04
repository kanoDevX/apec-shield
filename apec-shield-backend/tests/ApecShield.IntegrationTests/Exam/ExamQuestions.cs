using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.IntegrationTests.Exam;

/// <summary>Question factories. Secrets (keys, explanations) carry a marker so payload tests can search for them.</summary>
public static class ExamQuestions
{
    public const string Secret = "SECRET";

    public static QuestionContent SingleChoice(string text, decimal points = 1) =>
        new(QuestionType.SingleChoice, text, points,
            Options: [new OptionDraft("Right", IsCorrect: true), new OptionDraft("Wrong", IsCorrect: false)],
            Explanation: $"{Secret}-explanation");

    public static IReadOnlyList<QuestionContent> AllTypes() =>
    [
        SingleChoice("Single"),
        new(QuestionType.MultipleChoice, "Multiple", 2,
            Options: [new OptionDraft("A", true), new OptionDraft("B", true), new OptionDraft("C", false)],
            AnswerKey: new ChoiceKey(AllOrNothing: true)),
        new(QuestionType.TrueFalse, "True or false", 1, AnswerKey: new TrueFalseKey(true)),
        new(QuestionType.ShortAnswer, "Short", 1, AnswerKey: new ShortAnswerKey([$"{Secret}-accepted"])),
        new(QuestionType.Numeric, "Numeric", 1, AnswerKey: new NumericKey(9.81m, 0.0137m)),
        new(QuestionType.FillInTheBlanks, "Fill [[b1]]", 1, AnswerKey: new FillInTheBlanksKey([new BlankKey("b1", [$"{Secret}-blank"])])),
        new(QuestionType.Matching, "Match", 2, AnswerKey: new MatchingKey(
            [new MatchingPair("pair-one", "Porosity", "Pore volume"), new MatchingPair("pair-two", "Permeability", "Flow")])),
        new(QuestionType.Ordering, "Order", 1,
            Options: [new OptionDraft("First", false), new OptionDraft("Second", false), new OptionDraft("Third", false)]),
        new(QuestionType.Essay, "Essay", 5, AnswerKey: new EssayKey(300, $"{Secret}-rubric")),
    ];
}
