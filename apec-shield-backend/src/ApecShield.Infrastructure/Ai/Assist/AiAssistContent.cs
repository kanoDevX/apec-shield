using System.Text.Json;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Ai.Contracts;

namespace ApecShield.Infrastructure.Ai.Assist;

/// <summary>Question content in the shapes sent to the AI service (no student data).</summary>
internal static class AiAssistContent
{
    public static JsonElement? Key(AnswerKey? key) =>
        key is null ? null : JsonSerializer.SerializeToElement(key, DomainJson.Options);

    public static List<Question> Ordered(IEnumerable<Question> questions) =>
        questions.OrderBy(q => q.OrderIndex).ToList();

    public static TranslationQuestion Translation(Question question, string reference)
    {
        ArgumentNullException.ThrowIfNull(question);
        var options = question.Options.OrderBy(o => o.OrderIndex).Select(o => o.Text).ToList();
        return new TranslationQuestion(reference, question.Type, question.Text, options.Count == 0 ? null : options,
            Key(question.AnswerKey), question.Explanation);
    }

    public static ReviewQuestion Review(Question question, string reference, int position)
    {
        ArgumentNullException.ThrowIfNull(question);
        var options = question.Options.OrderBy(o => o.OrderIndex).Select(o => new DraftOption(o.Text, o.IsCorrect)).ToList();
        return new ReviewQuestion(reference, position, question.Type, question.Text, question.Points, question.Difficulty,
            options.Count == 0 ? null : options, Key(question.AnswerKey), question.Explanation);
    }
}
