using ApecShield.Domain.Attempts;

namespace ApecShield.Application.Features.Results;

/// <summary>
/// Outcome of a restore. <c>FrequentRestores</c>: this student's access to the test was restored more
/// than <see cref="FrequentThreshold"/> times (the UI warns the teacher).
/// </summary>
public sealed record RestoreResultDto(Guid AttemptId, AttemptStatus Status, int RemainingSeconds, int RestoreCount, bool FrequentRestores)
{
    public const int FrequentThreshold = 3;
}
