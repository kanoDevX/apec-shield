using System.Text.Json.Serialization;

namespace ApecShield.Domain.Questions.Keys;

/// <summary>
/// Correct-answer definition stored as JSON in <c>Question.AnswerKeyJson</c>. The discriminator
/// property is <c>type</c>. Never serialized to students.
/// </summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(ChoiceKey), "choice")]
[JsonDerivedType(typeof(TrueFalseKey), "trueFalse")]
[JsonDerivedType(typeof(ShortAnswerKey), "shortAnswer")]
[JsonDerivedType(typeof(NumericKey), "numeric")]
[JsonDerivedType(typeof(FillInTheBlanksKey), "fillInTheBlanks")]
[JsonDerivedType(typeof(MatchingKey), "matching")]
[JsonDerivedType(typeof(EssayKey), "essay")]
[JsonDerivedType(typeof(CalculatedKey), "calculated")]
public abstract record AnswerKey
{
    /// <summary>Returns the first problem found for the given question type, or <c>null</c> when valid.</summary>
    public abstract string? Validate(QuestionType type);
}
