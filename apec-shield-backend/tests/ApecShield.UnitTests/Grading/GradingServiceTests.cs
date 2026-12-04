using ApecShield.Application.Features.Grading;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;

namespace ApecShield.UnitTests.Grading;

public sealed class GradingServiceTests
{
    private readonly GradingService _grading = new();

    [Fact]
    public void SingleChoice_FullPointsOnlyForTheCorrectOption()
    {
        var question = Build(new QuestionContent(QuestionType.SingleChoice, "q", 3,
            Options: [new OptionDraft("a", true), new OptionDraft("b", false)]));

        _grading.Grade(question, new SingleChoiceAnswer(question.Options[0].Id)).ShouldBe(new QuestionGrade(3, true, false));
        _grading.Grade(question, new SingleChoiceAnswer(question.Options[1].Id)).Points.ShouldBe(0);
        _grading.Grade(question, null).ShouldBe(QuestionGrade.Zero);
    }

    [Theory]
    [InlineData(new[] { 0, 1 }, 2.0)]        // all correct
    [InlineData(new[] { 0 }, 1.0)]           // (1 − 0) / 2
    [InlineData(new[] { 0, 2 }, 0.0)]        // (1 − 1) / 2
    [InlineData(new[] { 2 }, 0.0)]           // never negative
    public void MultipleChoice_PartialCredit(int[] chosen, double expected)
    {
        var question = Build(MultipleChoice(allOrNothing: false));

        var grade = _grading.Grade(question, new MultipleChoiceAnswer(chosen.Select(i => question.Options[i].Id).ToList()));

        grade.Points.ShouldBe((decimal)expected);
    }

    [Fact]
    public void MultipleChoice_AllOrNothing()
    {
        var question = Build(MultipleChoice(allOrNothing: true));

        _grading.Grade(question, new MultipleChoiceAnswer([question.Options[0].Id])).Points.ShouldBe(0);
        _grading.Grade(question, new MultipleChoiceAnswer([question.Options[1].Id, question.Options[0].Id])).Points.ShouldBe(2);
    }

    [Theory]
    [InlineData("  darcy's   LAW ", true)]
    [InlineData("Darcy law", true)]
    [InlineData("Darcys law", false)]
    [InlineData("", false)]
    public void ShortAnswer_NormalisedComparison(string given, bool correct)
    {
        var question = Build(new QuestionContent(QuestionType.ShortAnswer, "q", 1,
            AnswerKey: new ShortAnswerKey(["Darcy's law", "Darcy law"])));

        _grading.Grade(question, new ShortAnswerAnswer(given)).IsCorrect.ShouldBe(correct);
    }

    [Fact]
    public void ShortAnswer_KazakhAndRussianLettersCompareCaseInsensitively()
    {
        var question = Build(new QuestionContent(QuestionType.ShortAnswer, "q", 1,
            AnswerKey: new ShortAnswerKey(["Мұнай қабаты", "ёмкость"], IgnoreDiacritics: true)));

        _grading.Grade(question, new ShortAnswerAnswer("МҰНАЙ ҚАБАТЫ")).IsCorrect.ShouldBeTrue();
        _grading.Grade(question, new ShortAnswerAnswer("емкость")).IsCorrect.ShouldBeTrue();
        _grading.Grade(question, new ShortAnswerAnswer("Мунай кабаты")).IsCorrect.ShouldBeFalse("Ұ and Қ are letters, not accents");
    }

    [Theory]
    [InlineData("Darcys law", true)]
    [InlineData("darcy's law!", true)]
    [InlineData("well known law", true)]
    [InlineData("wellknown law", false)]
    public void ShortAnswer_IgnorePunctuation_DropsMarksAndTreatsDashesAsSpaces(string given, bool correct)
    {
        var question = Build(new QuestionContent(QuestionType.ShortAnswer, "q", 1,
            AnswerKey: new ShortAnswerKey(["Darcy's law", "well-known law"], IgnorePunctuation: true)));

        _grading.Grade(question, new ShortAnswerAnswer(given)).IsCorrect.ShouldBe(correct);
    }

    [Fact]
    public void ShortAnswer_YoAndYe_AreEqualByDefault_AndDistinctWhenTheTeacherSaysSo()
    {
        var lenient = Build(new QuestionContent(QuestionType.ShortAnswer, "q", 1, AnswerKey: new ShortAnswerKey(["Ёмкость пласта"])));
        var strict = Build(new QuestionContent(QuestionType.ShortAnswer, "q", 1,
            AnswerKey: new ShortAnswerKey(["Ёмкость пласта"], TreatYoAsYe: false)));

        _grading.Grade(lenient, new ShortAnswerAnswer("емкость пласта")).IsCorrect.ShouldBeTrue();
        _grading.Grade(strict, new ShortAnswerAnswer("емкость пласта")).IsCorrect.ShouldBeFalse();
        _grading.Grade(strict, new ShortAnswerAnswer("ЁМКОСТЬ ПЛАСТА")).IsCorrect.ShouldBeTrue();
    }

    [Fact]
    public void FillInTheBlanks_UsesTheSameTextOptions_WithKazakhLettersKept()
    {
        var question = Build(new QuestionContent(QuestionType.FillInTheBlanks, "[[a]] [[b]]", 2,
            AnswerKey: new FillInTheBlanksKey([new BlankKey("a", ["Қысым"]), new BlankKey("b", ["ағын-жылдамдығы"])],
                IgnorePunctuation: true)));

        var grade = _grading.Grade(question, new FillInTheBlanksAnswer(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["a"] = "  ҚЫСЫМ.",
            ["b"] = "ағын жылдамдығы",
        }));

        grade.Points.ShouldBe(2);
        _grading.Grade(question, new FillInTheBlanksAnswer(new Dictionary<string, string>(StringComparer.Ordinal) { ["a"] = "кысым" }))
            .Points.ShouldBe(0, "Қ is a letter of its own");
    }

    [Theory]
    [InlineData(9.81, true)]
    [InlineData(9.86, true)]
    [InlineData(9.87, false)]
    public void Numeric_WithinTolerance(double value, bool correct)
    {
        var question = Build(new QuestionContent(QuestionType.Numeric, "g", 1, AnswerKey: new NumericKey(9.81m, 0.05m)));

        _grading.Grade(question, new NumericAnswer((decimal)value)).IsCorrect.ShouldBe(correct);
    }

    [Fact]
    public void FillInTheBlanks_PerBlank()
    {
        var question = Build(new QuestionContent(QuestionType.FillInTheBlanks, "[[b1]] and [[b2]]", 2,
            AnswerKey: new FillInTheBlanksKey([new BlankKey("b1", ["porosity"]), new BlankKey("b2", ["permeability"])])));

        var grade = _grading.Grade(question, new FillInTheBlanksAnswer(
            new Dictionary<string, string>(StringComparer.Ordinal) { ["b1"] = " Porosity ", ["b2"] = "viscosity" }));

        grade.Points.ShouldBe(1);
        grade.IsCorrect.ShouldBeFalse();
    }

    [Fact]
    public void Matching_PerPair()
    {
        var question = Build(new QuestionContent(QuestionType.Matching, "m", 3, AnswerKey: new MatchingKey(
            [new MatchingPair("p1", "a", "1"), new MatchingPair("p2", "b", "2"), new MatchingPair("p3", "c", "3")])));

        var grade = _grading.Grade(question, new MatchingAnswer(new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["p1"] = "p1", ["p2"] = "p3", ["p3"] = "p2",
        }));

        grade.Points.ShouldBe(1);
    }

    [Fact]
    public void Ordering_ExactOrPartialByPosition()
    {
        var exact = Build(Ordering(partial: false));
        var partial = Build(Ordering(partial: true));
        static IReadOnlyList<Guid> Swapped(Question q) => [q.Options[0].Id, q.Options[2].Id, q.Options[1].Id];

        _grading.Grade(exact, new OrderingAnswer(exact.Options.Select(o => o.Id).ToList())).Points.ShouldBe(3);
        _grading.Grade(exact, new OrderingAnswer(Swapped(exact))).Points.ShouldBe(0);
        _grading.Grade(partial, new OrderingAnswer(Swapped(partial))).Points.ShouldBe(1);
    }

    [Fact]
    public void Essay_NeedsManualGrading_AndWrongTypeScoresZero()
    {
        var essay = Build(new QuestionContent(QuestionType.Essay, "e", 5, AnswerKey: new EssayKey(300)));
        var trueFalse = Build(new QuestionContent(QuestionType.TrueFalse, "t", 1, AnswerKey: new TrueFalseKey(true)));

        _grading.Grade(essay, new EssayAnswer("text")).PendingManual.ShouldBeTrue();
        _grading.Grade(trueFalse, new NumericAnswer(1)).ShouldBe(QuestionGrade.Zero);
        _grading.Grade(trueFalse, new TrueFalseAnswer(true)).IsCorrect.ShouldBeTrue();
    }

    private static QuestionContent MultipleChoice(bool allOrNothing) =>
        new(QuestionType.MultipleChoice, "q", 2,
            Options: [new OptionDraft("a", true), new OptionDraft("b", true), new OptionDraft("c", false)],
            AnswerKey: new ChoiceKey(AllOrNothing: allOrNothing));

    private static QuestionContent Ordering(bool partial) =>
        new(QuestionType.Ordering, "o", 3,
            Options: [new OptionDraft("1", false), new OptionDraft("2", false), new OptionDraft("3", false)],
            AnswerKey: partial ? new ChoiceKey(PartialOrdering: true) : null);

    /// <summary>Builds a question through the aggregate and gives options ids (EF assigns them in production).</summary>
    private static Question Build(QuestionContent content)
    {
        var now = DateTimeOffset.UtcNow;
        var test = Test.Create(Guid.NewGuid(), new TestSettings("t", ContentLanguage.En, 10, now, now.AddHours(1)));
        var question = test.AddQuestion(content);
        var id = typeof(Entity).GetProperty(nameof(Entity.Id))!;
        foreach (var option in question.Options)
        {
            id.SetValue(option, Guid.NewGuid());
        }

        return question;
    }
}
