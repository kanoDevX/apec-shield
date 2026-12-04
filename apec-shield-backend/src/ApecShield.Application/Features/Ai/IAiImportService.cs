using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Ai;

/// <summary>AI question import: validates and stores the file and queues the job (the AI call happens in the background).</summary>
public interface IAiImportService
{
    Task<Result<AiJobAcceptedDto>> ImportAsync(AiImportRequest request, AiUpload upload, CancellationToken cancellationToken);
}
