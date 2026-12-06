using ApecShield.Domain.Ai;
using ApecShield.Infrastructure.Ai.Contracts;

namespace ApecShield.Infrastructure.Ai;

/// <summary>Signed calls to the AI service (spec §12.2). The URL comes only from validated configuration.</summary>
internal interface IAiServiceClient
{
    Task<AiSubmitOutcome> SubmitImportAsync(ImportMeta meta, ReadOnlyMemory<byte> file, string contentType,
        CancellationToken cancellationToken);

    Task<AiSubmitOutcome> SubmitGenerationAsync(GenerationMeta meta, ReadOnlyMemory<byte> file, string contentType,
        CancellationToken cancellationToken);

    /// <summary>Sends a JSON body built when the job was queued (translation, quality review, essay assist, calculated variants).</summary>
    Task<AiSubmitOutcome> SubmitPreparedAsync(AiJobType type, Guid jobId, string requestJson, CancellationToken cancellationToken);

    Task<AiSubmitOutcome> SubmitAttemptAnalysisAsync(AttemptAnalysisRequest request, CancellationToken cancellationToken);

    Task<AiSubmitOutcome> SubmitCohortAnalysisAsync(CohortAnalysisRequest request, CancellationToken cancellationToken);

    /// <summary>Polling fallback; <c>null</c> when the AI service is unreachable or does not know the job.</summary>
    Task<AiCallbackEnvelope?> GetJobAsync(Guid jobId, CancellationToken cancellationToken);
}
