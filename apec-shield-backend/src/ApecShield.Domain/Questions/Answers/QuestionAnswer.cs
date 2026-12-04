using System.Text.Json.Serialization;

namespace ApecShield.Domain.Questions.Answers;

/// <summary>A student's answer, stored as JSON in <c>AttemptQuestion.AnswerJson</c> (discriminator <c>type</c>).</summary>
[JsonPolymorphic(TypeDiscriminatorPropertyName = "type")]
[JsonDerivedType(typeof(SingleChoiceAnswer), "singleChoice")]
[JsonDerivedType(typeof(MultipleChoiceAnswer), "multipleChoice")]
[JsonDerivedType(typeof(TrueFalseAnswer), "trueFalse")]
[JsonDerivedType(typeof(ShortAnswerAnswer), "shortAnswer")]
[JsonDerivedType(typeof(NumericAnswer), "numeric")]
[JsonDerivedType(typeof(FillInTheBlanksAnswer), "fillInTheBlanks")]
[JsonDerivedType(typeof(MatchingAnswer), "matching")]
[JsonDerivedType(typeof(OrderingAnswer), "ordering")]
[JsonDerivedType(typeof(EssayAnswer), "essay")]
[JsonDerivedType(typeof(CalculatedAnswer), "calculated")]
public abstract record QuestionAnswer
{
    /// <summary>The question type this answer belongs to (not serialized; the discriminator carries it).</summary>
    [JsonIgnore]
    public QuestionType QuestionType => Kind;

    /// <summary>Protected so System.Text.Json never writes it.</summary>
    protected abstract QuestionType Kind { get; }

    /// <summary>Validates the shape and size of the payload; returns an error code or <c>null</c>.</summary>
    public abstract string? ValidateShape();
}
