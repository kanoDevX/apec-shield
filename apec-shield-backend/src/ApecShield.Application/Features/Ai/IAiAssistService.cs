using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Ai;

/// <summary>
/// The BE15 AI features (F21–F24 and calculated variants). Each request is checked (permission, target, quota units),
/// audited without content and queued; the AI service is called in the background.
/// </summary>
public interface IAiAssistService
{
    Task<Result<AiQuotedJobDto>> GenerateAsync(AiGenerateRequest request, AiUpload upload, CancellationToken cancellationToken);

    Task<Result<AiQuotedJobDto>> TranslateAsync(AiTranslateRequest request, CancellationToken cancellationToken);

    Task<Result<AiQuotedJobDto>> ReviewQualityAsync(AiQualityReviewRequest request, CancellationToken cancellationToken);

    Task<Result<AiQuotedJobDto>> AssistEssaysAsync(AiEssayAssistRequest request, CancellationToken cancellationToken);

    Task<Result<AiQuotedJobDto>> ProposeCalculatedAsync(AiCalculatedVariantsRequest request, CancellationToken cancellationToken);
}
