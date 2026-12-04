using ApecShield.Domain.Questions.Calculated;

namespace ApecShield.Domain.Questions.Answers;

/// <summary>The number typed for a calculated question, as text: <c>,</c> or <c>.</c> may be the decimal separator.</summary>
public sealed record CalculatedAnswer(string Value) : QuestionAnswer
{
    protected override QuestionType Kind => QuestionType.Calculated;

    public override string? ValidateShape() => CalculatedText.TryParseAnswer(Value, out _) ? null : "ANSWER_NUMBER_INVALID";
}
