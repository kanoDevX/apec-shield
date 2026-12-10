namespace ApecShield.Application.Features.Exam;

/// <summary>Queues the AI timing/integrity analysis of a finished attempt (connected in).</summary>
public interface IAttemptAnalysisScheduler
{
    /// <summary>Adds the request to the current unit of work (or records it for later); never throws for AI outages.</summary>
    void Enqueue(Guid attemptId);
}
