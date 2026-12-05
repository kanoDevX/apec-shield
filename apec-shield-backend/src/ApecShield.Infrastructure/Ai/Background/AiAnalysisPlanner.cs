using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai.Background;

/// <summary>
/// Automatic analysis triggers (system scope). An attempt is analysed once (an attempt-analysis job of any status
/// exists → done) when its test has at least <c>AttemptAnalysisMinimumCohort</c> finished attempts or is over
/// (closed or past its window); a test that is over gets one cohort analysis. Only recent attempts and tests
/// (<c>AutomaticAnalysisLookbackDays</c>) are considered. Automatic jobs belong to the test owner and are free.
/// </summary>
internal sealed class AiAnalysisPlanner(
    ApecShieldDbContext db,
    AiJobRegistry registry,
    IOptions<AiServiceOptions> options,
    ISystemSettings settings,
    TimeProvider time)
{
    private const int BatchSize = 50;
    private const int MinimumCohortForCollusion = 2;

    public async Task<int> PlanAsync(CancellationToken cancellationToken)
    {
        if (!await settings.GetBoolAsync(SettingKeys.AiEnabled, cancellationToken))
        {
            return 0; // Ai.Enabled = false (F17): no automatic analysis
        }

        var now = time.GetUtcNow();
        var since = now.AddDays(-options.Value.AutomaticAnalysisLookbackDays);
        var created = 0;
        foreach (var candidate in await AttemptCandidatesAsync(now, since, cancellationToken))
        {
            var job = AiJob.QueueAttemptAnalysis(candidate.OwnerId, candidate.TestId, candidate.TargetId, automatic: true,
                candidate.Language, now);
            created += await registry.AddAsync(job, cancellationToken) == job.Id ? 1 : 0;
        }

        foreach (var candidate in await CohortCandidatesAsync(now, since, cancellationToken))
        {
            var job = AiJob.QueueCohortAnalysis(candidate.OwnerId, candidate.TestId, automatic: true, candidate.Language, now);
            created += await registry.AddAsync(job, cancellationToken) == job.Id ? 1 : 0;
        }

        return created;
    }

    private Task<List<PlannedAnalysis>> AttemptCandidatesAsync(DateTimeOffset now, DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var finished = AttemptStatusRules.Finished;
        var minimum = options.Value.AttemptAnalysisMinimumCohort;
        return (from a in db.Attempts
                where finished.Contains(a.Status) && a.StartedAt >= since && !a.IsPractice
                      && !db.AiJobs.Any(j => j.Type == AiJobType.AttemptAnalysis && j.TargetId == a.Id)
                join t in db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly) on a.TestId equals t.Id
                where !t.IsArchived
                      && (t.Status == TestStatus.Closed || t.AvailableUntil <= now
                          || db.Attempts.Count(x => x.TestId == t.Id && finished.Contains(x.Status)) >= minimum)
                join m in db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly) on t.ModuleId equals m.Id
                join u in db.Users on m.OwnerTeacherId equals u.Id
                orderby a.StartedAt
                select new PlannedAnalysis(a.Id, t.Id, m.OwnerTeacherId, u.PreferredLanguage))
            .Take(BatchSize).ToListAsync(cancellationToken);
    }

    private Task<List<PlannedAnalysis>> CohortCandidatesAsync(DateTimeOffset now, DateTimeOffset since,
        CancellationToken cancellationToken)
    {
        var finished = AttemptStatusRules.Finished;
        return (from t in db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly)
                where !t.IsArchived && t.AvailableUntil >= since && t.Kind != TestKind.Practice
                      && (t.Status == TestStatus.Closed || (t.Status == TestStatus.Published && t.AvailableUntil <= now))
                      && !db.AiJobs.Any(j => j.Type == AiJobType.CohortAnalysis && j.TargetId == t.Id)
                      && db.Attempts.Count(x => x.TestId == t.Id && finished.Contains(x.Status)) >= MinimumCohortForCollusion
                      && !db.Attempts.Any(x => x.TestId == t.Id && AttemptStatusRules.Active.Contains(x.Status))
                join m in db.Modules.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly) on t.ModuleId equals m.Id
                join u in db.Users on m.OwnerTeacherId equals u.Id
                orderby t.AvailableUntil
                select new PlannedAnalysis(t.Id, t.Id, m.OwnerTeacherId, u.PreferredLanguage))
            .Take(BatchSize).ToListAsync(cancellationToken);
    }
}
