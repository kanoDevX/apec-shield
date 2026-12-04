using ApecShield.Application.Common.Results;
using ApecShield.Application.Common.Text;
using ApecShield.Application.Features.Questions;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Persistence;

namespace ApecShield.Infrastructure.Content;

/// <summary>Turns requests into sanitized domain content, and questions into teacher DTOs.</summary>
internal sealed class QuestionMapper(ImageAccess images, IRichTextSanitizer sanitizer)
{
    public const string ImageNotFoundCode = "IMAGE_NOT_FOUND";

    /// <summary>Sanitizes all rich text and checks that the teacher may use a referenced image (see <see cref="ImageAccess"/>).</summary>
    public async Task<Result<QuestionContent>> ToContentAsync(SaveQuestionRequest request, Guid teacherId, QuestionSource source,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (request.ImageFileId is { } imageId && !await images.TeacherMayUseAsync(imageId, teacherId, cancellationToken))
        {
            return Error.Validation(ImageNotFoundCode, [new FieldError("imageFileId", ImageNotFoundCode)]);
        }

        return Sanitize(request, source);
    }

    /// <summary>The sanitizing part of <see cref="ToContentAsync"/>, without the image check (the caller owns the image).</summary>
    public QuestionContent Sanitize(SaveQuestionRequest request, QuestionSource source)
    {
        ArgumentNullException.ThrowIfNull(request);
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
            source == QuestionSource.AiImport ? request.AiConfidence : null,
            request.TimeLimitSeconds);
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
            RowVersions.Encode(question.RowVersion),
            question.BankQuestionId,
            question.BankVersionNo,
            question.TimeLimitSeconds);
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
        CalculatedKey { Variables: not null } calculated => calculated with
        {
            Unit = PlainOrNull(calculated.Unit),
            Variables = calculated.Variables.Select(v => v is null ? v! : v with { Unit = PlainOrNull(v.Unit) }).ToList(),
        },
        _ => key,
    };

    private string? PlainOrNull(string? text) => string.IsNullOrWhiteSpace(text) ? null : sanitizer.ToPlainText(text).Trim();
}
