using ApecShield.Application.Features.Monitoring;
using ApecShield.Domain.Attempts;

namespace ApecShield.Infrastructure.Results;

/// <summary>Builds live monitor rows from a loaded attempt (questions included).</summary>
internal static class LiveRows
{
    public static LiveAttemptDto From(Attempt attempt, string fullName, string userName, DateTimeOffset now, bool online) =>
        new(
            attempt.Id,
            attempt.StudentId,
            fullName,
            userName,
            attempt.AttemptNumber,
            attempt.Status,
            attempt.StartedAt,
            attempt.DeadlineAt,
            attempt.RemainingSeconds(now),
            attempt.Questions.Count(q => q.Answer is not null),
            attempt.Questions.Count,
            attempt.ViolationCount,
            attempt.WarningCount,
            attempt.CheatingSuspected,
            attempt.RestoreCount,
            online,
            attempt.LastHeartbeatAt);
}
