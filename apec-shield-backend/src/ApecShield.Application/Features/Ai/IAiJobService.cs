using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Ai;

/// <summary>The calling teacher's AI jobs and on-demand analyses. Foreign ids behave like missing ones (404).</summary>
public interface IAiJobService
{
    Task<Result<AiJobDto>> GetAsync(Guid jobId, CancellationToken cancellationToken);

    /// <summary>Re-runs the integrity analysis of a finished attempt; returns the pending job if one exists.</summary>
    Task<Result<AiJobAcceptedDto>> AnalyseAttemptAsync(Guid attemptId, CancellationToken cancellationToken);

    /// <summary>Collusion analysis across the finished attempts of a test; returns the pending job if one exists.</summary>
    Task<Result<AiJobAcceptedDto>> AnalyseCohortAsync(Guid testId, CancellationToken cancellationToken);
}
