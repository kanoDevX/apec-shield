using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Exam;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace ApecShield.Infrastructure.Results;

/// <summary>
/// Decides whether correct answers of a test may be shown to students: the test is closed (or its
/// window, including every personal extension, has passed) and no attempt is still active. Quiz and
/// Practice tests show them right after the attempt (F10). Row-level
/// security limits a student's session to their own rows, so the check runs in a separate scope with
/// the system identity and returns only a yes / no.
/// </summary>
internal sealed class ReviewWindow(IServiceScopeFactory scopes, ExamClock clock)
{
    public async Task<bool> IsOpenAsync(Test test, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(test);
        if (test.Kind != TestKind.Exam)
        {
            return true;
        }

        var overrideEnd = await LatestOverrideEndAsync(test.Id, cancellationToken);
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();

        if (test.Status is not (TestStatus.Closed or TestStatus.Archived))
        {
            var latestPersonal = await db.TestStudentOverrides.AsNoTracking()
                .Where(o => o.TestId == test.Id && o.AvailableUntil != null)
                .MaxAsync(o => o.AvailableUntil, cancellationToken);
            var end = test.WindowEnd(latestPersonal);
            if (clock.Now < end || (overrideEnd is { } extended && clock.Now < extended))
            {
                return false;
            }
        }

        return !await db.Attempts.AnyAsync(a => a.TestId == test.Id && AttemptStatusRules.Active.Contains(a.Status), cancellationToken);
    }

    /// <summary>The latest window end any teacher override gives (F09); answers stay hidden until then.</summary>
    private async Task<DateTimeOffset?> LatestOverrideEndAsync(Guid testId, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
        return await db.TestOverrides.AsNoTracking().Where(o => o.TestId == testId && o.AvailableUntil != null)
            .MaxAsync(o => o.AvailableUntil, cancellationToken);
    }
}
