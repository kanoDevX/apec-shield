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
/// hash (constant-time) and, when asked, the attempt is still in progress.
/// </summary>
internal sealed class ExamSessionGate(ApecShieldDbContext db)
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

        if (requireInProgress && attempt.Status != AttemptStatus.InProgress)
        {
            return ExamErrors.NotInProgress;
        }

        return new ExamContext(attempt, test);
    }

    public static bool TokenMatches(Attempt attempt, string? token) =>
        !string.IsNullOrEmpty(token) && TokenHashing.FixedTimeEquals(TokenHashing.Sha256Hex(token), attempt.ExamSessionTokenHash);
}
