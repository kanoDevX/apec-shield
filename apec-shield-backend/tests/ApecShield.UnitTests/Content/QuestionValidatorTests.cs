using ApecShield.Application.Features.Questions;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;

namespace ApecShield.UnitTests.Content;

public sealed class QuestionValidatorTests
{
    private readonly SaveQuestionRequestValidator _validator = new SaveQuestionRequestValidator();

    [Fact]
    public void SingleChoice_WithTwoCorrectOptions_IsInvalid() =>
        Codes(new SaveQuestionRequest(QuestionType.SingleChoice, "Q", Options: [new("a", true), new("b", true)]))
            .ShouldContain("SINGLE_CHOICE_NEEDS_ONE_CORRECT");

    [Fact]
    public void ChoiceWithOneOption_IsInvalid() =>
        Codes(new SaveQuestionRequest(QuestionType.MultipleChoice, "Q", Options: [new("a", true)])).ShouldContain("OPTIONS_COUNT");

    [Fact]
    public void Points_MustUseHalfSteps() =>
        Codes(new SaveQuestionRequest(QuestionType.TrueFalse, "Q", Points: 1.3m, AnswerKey: new TrueFalseKey(true)))
            .ShouldContain("POINTS_STEP");

    [Fact]
    public void FillInTheBlanks_PlaceholdersMustMatchKeys()
    {
        var key = new FillInTheBlanksKey([new BlankKey("a", ["x"]), new BlankKey("b", ["y"])]);

        Codes(new SaveQuestionRequest(QuestionType.FillInTheBlanks, "Water is [[a]].", AnswerKey: key)).ShouldContain("BLANKS_MISMATCH");
        Codes(new SaveQuestionRequest(QuestionType.FillInTheBlanks, "[[a]] and [[b]]", AnswerKey: key)).ShouldBeEmpty();
    }

    [Fact]
    public void Matching_LeftSidesMustBeUnique() =>
        Codes(new SaveQuestionRequest(QuestionType.Matching, "Match",
                AnswerKey: new MatchingKey([new MatchingPair("1", "Fe", "Iron"), new MatchingPair("2", "fe", "Gold")])))
            .ShouldContain("PAIR_LEFT_DUPLICATE");

    [Fact]
    public void Essay_MaxWordsRange() =>
        Codes(new SaveQuestionRequest(QuestionType.Essay, "Write", AnswerKey: new EssayKey(5))).ShouldNotBeEmpty();

    [Fact]
    public void NonChoiceQuestion_RequiresKey() =>
        Codes(new SaveQuestionRequest(QuestionType.Numeric, "2+2")).ShouldContain("ANSWER_KEY_REQUIRED");

    [Fact]
    public void ValidNumeric_Passes() =>
        Codes(new SaveQuestionRequest(QuestionType.Numeric, "2+2", AnswerKey: new NumericKey(4, 0))).ShouldBeEmpty();

    private List<string> Codes(SaveQuestionRequest request) =>
        _validator.Validate(request).Errors.Select(e => e.ErrorCode).ToList();
}
