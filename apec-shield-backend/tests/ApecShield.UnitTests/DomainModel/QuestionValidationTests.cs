using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;

namespace ApecShield.UnitTests.DomainModel;

public sealed class QuestionValidationTests
{
    private static Question Add(QuestionContent content)
    {
        var now = DateTimeOffset.UtcNow;
        var test = Test.Create(Guid.NewGuid(), new TestSettings("T", ContentLanguage.Ru, 30, now, now.AddDays(1)));
        return test.AddQuestion(content);
    }

    public static TheoryData<QuestionContent, string?> Cases() => new()
    {
        { new(QuestionType.MultipleChoice, "Q", 2, Options: [new("A", false), new("B", false)]), "QUESTION_NO_CORRECT_OPTION" },
        { new(QuestionType.MultipleChoice, "Q", 2, Options: [new("A", true), new("B", true), new("C", false)]), null },
        { new(QuestionType.Ordering, "Q", 1, Options: [new("Only", false)]), "QUESTION_OPTIONS_TOO_FEW" },
        { new(QuestionType.TrueFalse, "Q", 1), "QUESTION_ANSWER_KEY_REQUIRED" },
        { new(QuestionType.TrueFalse, "Q", 1, AnswerKey: new TrueFalseKey(true)), null },
        { new(QuestionType.Numeric, "g?", 1, AnswerKey: new NumericKey(9.81m, 0.05m, "m/s²")), null },
        { new(QuestionType.ShortAnswer, "Law?", 1, AnswerKey: new ShortAnswerKey(["Darcy's law", "Darcy law"])), null },
        { new(QuestionType.Essay, "Explain", 5, AnswerKey: new EssayKey(300, "rubric")), null },
        {
            new(QuestionType.FillInTheBlanks, "The [[b1]] of rock", 1,
                AnswerKey: new FillInTheBlanksKey([new BlankKey("b1", ["porosity"])])),
            null
        },
        {
            new(QuestionType.Matching, "Match", 2,
                AnswerKey: new MatchingKey([new MatchingPair("p1", "Darcy", "Permeability"), new MatchingPair("p2", "Archie", "Saturation")])),
            null
        },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void Validate_ReportsTheFirstProblem(QuestionContent content, string? expected)
    {
        Add(content).Validate().ShouldBe(expected);
    }

    [Fact]
    public void AnswerKeyOfWrongType_IsRejectedOnInput()
    {
        Should.Throw<DomainException>(() => Add(new QuestionContent(QuestionType.Numeric, "Q", 1, AnswerKey: new TrueFalseKey(true))))
            .Code.ShouldBe("KEY_TYPE_MISMATCH");
    }

    [Fact]
    public void Options_AreNotAllowedForTextTypes()
    {
        Should.Throw<DomainException>(() => Add(new QuestionContent(QuestionType.Essay, "Q", 1,
                Options: [new("A", true)], AnswerKey: new EssayKey(100))))
            .Code.ShouldBe("QUESTION_OPTIONS_NOT_ALLOWED");
    }

    [Fact]
    public void Image_RequiresAltText()
    {
        Should.Throw<DomainException>(() => Add(new QuestionContent(QuestionType.TrueFalse, "Q", 1,
                AnswerKey: new TrueFalseKey(false), ImageFileId: Guid.NewGuid())))
            .Code.ShouldBe("QUESTION_IMAGE_ALT_REQUIRED");
    }
}
