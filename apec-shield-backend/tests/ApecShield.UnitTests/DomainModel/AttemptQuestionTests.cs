using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Answers;

namespace ApecShield.UnitTests.DomainModel;

public sealed class AttemptQuestionTests
{
    private static readonly DateTimeOffset Now = AttemptFactory.Start.AddMinutes(1);

    [Fact]
    public void SetAnswer_CountsOnlyRealChanges()
    {
        var slot = AttemptFactory.InProgress().QuestionAt(1);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        slot.SetAnswer(QuestionType.MultipleChoice, new MultipleChoiceAnswer([a]), Now).ShouldBeTrue();
        slot.AnswerChangeCount.ShouldBe(0);

        slot.SetAnswer(QuestionType.MultipleChoice, new MultipleChoiceAnswer([a]), Now.AddSeconds(5)).ShouldBeFalse();
        slot.AnswerChangeCount.ShouldBe(0, "same answer (new list instance) is not a change");
        slot.AnsweredAt.ShouldBe(Now);

        slot.SetAnswer(QuestionType.MultipleChoice, new MultipleChoiceAnswer([a, b]), Now.AddSeconds(9)).ShouldBeTrue();
        slot.AnswerChangeCount.ShouldBe(1);
        slot.AnsweredAt.ShouldBe(Now.AddSeconds(9));
    }

    [Fact]
    public void SetAnswer_RejectsAnswerOfAnotherType()
    {
        var slot = AttemptFactory.InProgress().QuestionAt(1);

        Should.Throw<DomainException>(() => slot.SetAnswer(QuestionType.Essay, new TrueFalseAnswer(true), Now))
            .Code.ShouldBe("ANSWER_TYPE_MISMATCH");
    }

    [Fact]
    public void SetAnswer_RejectsOversizedText()
    {
        var slot = AttemptFactory.InProgress().QuestionAt(1);

        Should.Throw<DomainException>(() =>
                slot.SetAnswer(QuestionType.ShortAnswer, new ShortAnswerAnswer(new string('x', 201)), Now))
            .Code.ShouldBe("ANSWER_TEXT_INVALID");
    }

    [Fact]
    public void Visits_AccumulateServerMeasuredTime()
    {
        var slot = AttemptFactory.InProgress().QuestionAt(2);
        var visit = QuestionVisit.Enter(Guid.NewGuid(), slot.QuestionId, Now);

        slot.MarkViewed(Now);
        slot.AddTime(visit.Leave(Now.AddSeconds(42)));

        slot.TotalTimeMs.ShouldBe(42_000);
        slot.VisitCount.ShouldBe(1);
        slot.FirstViewedAt.ShouldBe(Now);
        Should.Throw<DomainException>(() => visit.Leave(Now.AddSeconds(50)));
    }

    [Fact]
    public void QuestionAt_UnknownPosition_Throws()
    {
        Should.Throw<DomainException>(() => AttemptFactory.InProgress().QuestionAt(99))
            .Code.ShouldBe("ATTEMPT_POSITION_INVALID");
    }
}
