using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// The checks in front of every exam call: the attempt belongs to the caller (otherwise 404, the
/// attempt's existence is not revealed), the presented exam session token matches the stored SHA-256
/// hash (constant-time), the client is inside the test's networks (F08: leaving them ends a running attempt
/// with <c>NetworkNotAllowed</c>) and, when asked, the attempt is still in progress (a paused classroom
/// session answers <c>ATTEMPT_PAUSED</c>).
/// </summary>
internal sealed class ExamSessionGate(ApecShieldDbContext db, NetworkGuard networks, IViolationPolicy policy)
{
    public async Task<Result<ExamContext>> OpenAsync(Guid attemptId, ExamCaller caller, bool requireInProgress,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(caller);
        var attempt = await db.Attempts
            .Include(a => a.Questions)
            .SingleOrDefaultAsync(a => a.Id == attemptId && a.StudentId == caller.StudentId, cancellationToken);
        if (attempt is null)
        {
            return ExamErrors.AttemptNotFound;
        }

        if (!TokenMatches(attempt, caller.SessionToken))
        {
            return ExamErrors.SessionInvalid;
        }

        var test = await db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == attempt.TestId, cancellationToken);
        if (test is null)
        {
            return ExamErrors.AttemptNotFound;
        }

        if (!await networks.AllowsAsync(test.Id, caller.Address, cancellationToken))
        {
            if (attempt.Status == AttemptStatus.InProgress)
            {
                await policy.ApplyAsync(attempt, test.AntiCheat,
                    new ViolationReport(ViolationType.NetworkNotAllowed, DetailsJson: """{"source":"request"}"""), cancellationToken);
            }

            return ExamErrors.NetworkNotAllowed;
        }

        if (requireInProgress && attempt.Status == AttemptStatus.Paused)
        {
            return ExamErrors.AttemptPaused;
        }

        if (requireInProgress && attempt.Status != AttemptStatus.InProgress)
        {
            return ExamErrors.NotInProgress;
        }

        return new ExamContext(attempt, test);
    }

    public static bool TokenMatches(Attempt attempt, string? token) =>
        !string.IsNullOrEmpty(token) && TokenHashing.FixedTimeEquals(TokenHashing.Sha256Hex(token), attempt.ExamSessionTokenHash);
}
