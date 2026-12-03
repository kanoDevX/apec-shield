using ApecShield.Application.Common.Results;
using ApecShield.Application.Common.Text;
using ApecShield.Application.Features.Questions;
using ApecShield.Domain.Files;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Content;

/// <summary>Turns requests into sanitized domain content, and questions into teacher DTOs.</summary>
internal sealed class QuestionMapper(ApecShieldDbContext db, IRichTextSanitizer sanitizer)
{
    public const string ImageNotFoundCode = "IMAGE_NOT_FOUND";

    /// <summary>Sanitizes all rich text and checks that a referenced image belongs to the teacher.</summary>
    public async Task<Result<QuestionContent>> ToContentAsync(SaveQuestionRequest request, Guid teacherId, QuestionSource source,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ImageFileId is { } imageId
            && !await db.StoredFiles.AnyAsync(f => f.Id == imageId && f.OwnerId == teacherId && f.Purpose == FilePurpose.QuestionImage,
                cancellationToken))
        {
            return Error.Validation(ImageNotFoundCode, [new FieldError("imageFileId", ImageNotFoundCode)]);
        }

        return new QuestionContent(
            request.Type,
            sanitizer.Sanitize(request.Text),
            request.Points,
            request.Difficulty,
            request.Options?.Select(o => new OptionDraft(sanitizer.Sanitize(o.Text), o.IsCorrect)).ToList(),
            SanitizeKey(request.AnswerKey) ?? DefaultKey(request.Type),
            request.Explanation is null ? null : sanitizer.Sanitize(request.Explanation),
            request.ImageFileId,
            request.ImageAltText is null ? null : sanitizer.ToPlainText(request.ImageAltText),
            source,
            source == QuestionSource.AiImport ? request.AiConfidence : null);
    }

    public static TeacherQuestionDto ToDto(Question question)
    {
        ArgumentNullException.ThrowIfNull(question);
        return new TeacherQuestionDto(
            question.Id,
            question.Type,
            question.Text,
            question.Points,
            question.Difficulty,
            question.OrderIndex,
            question.Options.OrderBy(o => o.OrderIndex)
                .Select(o => new TeacherOptionDto(o.Id, o.Text, o.IsCorrect, o.OrderIndex)).ToList(),
            question.AnswerKey,
            question.Explanation,
            question.ImageFileId,
            question.ImageAltText,
            question.Source,
            question.AiConfidence,
            RowVersions.Encode(question.RowVersion));
    }

    /// <summary>Choice-based types work without an explicit key.</summary>
    private static ChoiceKey? DefaultKey(QuestionType type) => QuestionTypeRules.UsesOptions(type) ? new ChoiceKey() : null;

    /// <summary>Texts shown to students as plain text lose any markup; accepted answers are compared, never rendered.</summary>
    private AnswerKey? SanitizeKey(AnswerKey? key) => key switch
    {
        MatchingKey matching => matching with
        {
            Pairs = matching.Pairs.Select(p => p with { Left = sanitizer.ToPlainText(p.Left), Right = sanitizer.ToPlainText(p.Right) })
                .ToList(),
        },
        EssayKey { Rubric: not null } essay => essay with { Rubric = sanitizer.Sanitize(essay.Rubric) },
        _ => key,
    };
}
