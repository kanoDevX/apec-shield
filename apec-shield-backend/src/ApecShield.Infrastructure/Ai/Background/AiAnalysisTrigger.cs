using ApecShield.Application.Features.Exam;

namespace ApecShield.Infrastructure.Ai.Background;

/// <summary>
/// <see cref="IAttemptAnalysisScheduler"/> of the AI gateway: a finished attempt only wakes the planner, which decides
/// from the database whether the cohort baseline is reached (≥ N finished attempts, or the test closed) and queues the
/// analysis exactly once. Never touches the exam's unit of work and never fails the exam flow.
/// </summary>
internal sealed class AiAnalysisTrigger(AiWorkSignal signal) : IAttemptAnalysisScheduler
{
    public void Enqueue(Guid attemptId) => signal.Notify();
}
