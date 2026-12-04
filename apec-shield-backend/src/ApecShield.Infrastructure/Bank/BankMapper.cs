using System.Text;
using ApecShield.Application.Common.Text;
using ApecShield.Application.Features.Bank;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Persistence;

namespace ApecShield.Infrastructure.Bank;

/// <summary>Bank DTOs, plain search text and question copies.</summary>
internal sealed class BankMapper(IRichTextSanitizer sanitizer)
{
    public const int PreviewLength = 200;

    /// <summary>Plain text of question, options, accepted answers and explanation (lower-cased by the domain).</summary>
    public string SearchText(QuestionContent content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var text = new StringBuilder(sanitizer.ToPlainText(content.Text));
        foreach (var option in content.Options ?? [])
        {
            text.Append(' ').Append(sanitizer.ToPlainText(option.Text));
        }

        if (content.AnswerKey is MatchingKey matching)
        {
            foreach (var pair in matching.Pairs)
            {
                text.Append(' ').Append(pair.Left).Append(' ').Append(pair.Right);
            }
        }

        if (content.Explanation is not null)
        {
            text.Append(' ').Append(sanitizer.ToPlainText(content.Explanation));
        }

        return text.ToString();
    }

    public string Preview(string html)
    {
        var plain = sanitizer.ToPlainText(html).Trim();
        return plain.Length <= PreviewLength ? plain : plain[..PreviewLength] + "…";
    }

    public static BankQuestionDto ToDto(BankQuestion question, BankQuestionVersion current, bool canEdit)
    {
        ArgumentNullException.ThrowIfNull(question);
        return new BankQuestionDto(question.Id, question.CategoryId, question.Tags.Select(t => t.Value).Order(StringComparer.Ordinal).ToList(),
            question.CurrentVersionNo, question.IsArchived, canEdit, ToVersionDto(current), RowVersions.Encode(question.RowVersion));
    }

    public static BankVersionDto ToVersionDto(BankQuestionVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return new BankVersionDto(version.Id, version.VersionNo, version.Type, version.Text, version.Points, version.Difficulty,
            version.Options, version.AnswerKey, version.Explanation, version.ImageFileId, version.ImageAltText, version.Source,
            version.AiConfidence, version.CreatedByUserId, version.CreatedAt, version.TimeLimitSeconds);
    }

    public static BankVersionRef RefOf(BankQuestionVersion version)
    {
        ArgumentNullException.ThrowIfNull(version);
        return new BankVersionRef(version.BankQuestionId, version.Id, version.VersionNo);
    }

    /// <summary>The content of a test question, e.g. to save it to the bank or copy it to another test.</summary>
    public static QuestionContent ContentOf(Question question)
    {
        ArgumentNullException.ThrowIfNull(question);
        return new QuestionContent(
            question.Type, question.Text, question.Points, question.Difficulty,
            question.Options.OrderBy(o => o.OrderIndex).Select(o => new OptionDraft(o.Text, o.IsCorrect)).ToList(),
            question.AnswerKey, question.Explanation, question.ImageFileId, question.ImageAltText,
            question.Source, question.AiConfidence, question.TimeLimitSeconds);
    }
}
