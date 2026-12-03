using ApecShield.Domain.Common;

namespace ApecShield.Domain.Questions.Answers;

public sealed record EssayAnswer(string Text) : QuestionAnswer
{
    protected override QuestionType Kind => QuestionType.Essay;

    public override string? ValidateShape() =>
        Text is null || Text.Length > DomainLimits.EssayAnswer ? "ANSWER_TEXT_INVALID" : null;
}
