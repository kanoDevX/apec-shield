using ApecShield.Domain.Common;

namespace ApecShield.Domain.Questions.Answers;

public sealed record ShortAnswerAnswer(string Text) : QuestionAnswer
{
    protected override QuestionType Kind => QuestionType.ShortAnswer;

    public override string? ValidateShape() =>
        Text is null || Text.Length > DomainLimits.ShortAnswer ? "ANSWER_TEXT_INVALID" : null;
}
