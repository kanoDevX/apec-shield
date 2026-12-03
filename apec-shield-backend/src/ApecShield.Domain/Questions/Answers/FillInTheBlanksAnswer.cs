using ApecShield.Domain.Common;

namespace ApecShield.Domain.Questions.Answers;

/// <summary>Blank id → text typed by the student.</summary>
public sealed record FillInTheBlanksAnswer(IReadOnlyDictionary<string, string> Blanks) : QuestionAnswer
{
    protected override QuestionType Kind => QuestionType.FillInTheBlanks;

    public override string? ValidateShape()
    {
        if (Blanks is null || Blanks.Count > 50)
        {
            return "ANSWER_BLANKS_INVALID";
        }

        return Blanks.Any(b => b.Key.Length > 32 || b.Value is null || b.Value.Length > DomainLimits.ShortAnswer)
            ? "ANSWER_BLANKS_INVALID"
            : null;
    }
}
