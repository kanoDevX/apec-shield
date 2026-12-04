using ApecShield.Domain.Common;

namespace ApecShield.Domain.Questions;

/// <summary>Checks question content without a test, e.g. for an import preview.</summary>
public static class QuestionContentRules
{
    /// <summary>The first problem that would stop saving or publishing the content, or <c>null</c> when it is complete.</summary>
    public static string? Problem(QuestionContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        try
        {
            return Question.Create(content, 0).Validate();
        }
        catch (DomainException ex)
        {
            return ex.Code;
        }
    }
}
