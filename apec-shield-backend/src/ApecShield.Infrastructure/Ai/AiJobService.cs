using System.Text.Json;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Common;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Results;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai;

/// <summary>
/// The teacher's AI jobs and on-demand analyses. A job is visible to the teacher who requested it (automatic jobs:
/// the test owner); an attempt or test of another teacher behaves like a missing one.
/// </summary>
internal sealed class AiJobService(
    ApecShieldDbContext db,
    OwnedAttempts attempts,
    OwnedContent owned,
    AiJobRegistry registry,
    IAuditLogger audit,
    TimeProvider time) : IAiJobService
{
    private const int MinimumCohort = 2;

    public async Task<Result<AiJobDto>> GetAsync(Guid jobId, CancellationToken cancellationToken)
    {
        var teacherId = owned.TeacherId;
        var job = await db.AiJobs.AsNoTracking()
            .SingleOrDefaultAsync(j => j.Id == jobId && j.RequestedById == teacherId, cancellationToken);
        if (job is null)
        {
            return Error.NotFound(AiErrors.JobNotFound);
        }

        JsonElement? result = null;
        IReadOnlyList<Guid>? reportIds = null;
        if (job.Type == AiJobType.QuestionImport)
        {
            if (job.Status == AiJobStatus.Completed && job.ResultJson is { } json)
            {
                using var document = JsonDocument.Parse(json);
                result = document.RootElement.Clone();
            }
        }
        else
        {
            reportIds = await db.IntegrityReports.Where(r => r.SourceJobId == job.Id).Select(r => r.Id)
                .ToListAsync(cancellationToken);
        }

        return new AiJobDto(job.Id, job.Type, job.Status, job.TestId, job.TargetId, job.IsAutomatic, job.CreatedAt,
            job.CompletedAt, job.ErrorCode, job.ModelUsed, result, reportIds);
    }

    public async Task<Result<AiJobAcceptedDto>> AnalyseAttemptAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        var attempt = await attempts.Query().AsNoTracking()
            .Select(a => new { a.Id, a.TestId, a.Status })
            .SingleOrDefaultAsync(a => a.Id == attemptId, cancellationToken);
        if (attempt is null)
        {
            return ResultsErrors.AttemptNotFound;
        }

        if (!attempt.Status.IsFinished())
        {
            return Error.Conflict(AiErrors.AttemptNotFinished, "Only finished attempts can be analysed.");
        }

        if (await registry.PendingAsync(AiJobType.AttemptAnalysis, attempt.Id, cancellationToken) is { } pending)
        {
            return new AiJobAcceptedDto(pending);
        }

        var job = AiJob.QueueAttemptAnalysis(owned.TeacherId, attempt.TestId, attempt.Id, automatic: false,
            await LanguageAsync(cancellationToken), time.GetUtcNow());
        return await QueueAsync(job, cancellationToken);
    }

    public async Task<Result<AiJobAcceptedDto>> AnalyseCohortAsync(Guid testId, CancellationToken cancellationToken)
    {
        if (!await owned.Tests().AnyAsync(t => t.Id == testId, cancellationToken))
        {
            return ResultsErrors.TestNotFound;
        }

        var finished = AttemptStatusRules.Finished;
        if (await db.Attempts.CountAsync(a => a.TestId == testId && !a.IsPractice && finished.Contains(a.Status), cancellationToken) < MinimumCohort)
        {
            return Error.Conflict(AiErrors.CohortTooSmall, $"At least {MinimumCohort} finished attempts are needed.");
        }

        if (await registry.PendingAsync(AiJobType.CohortAnalysis, testId, cancellationToken) is { } pending)
        {
            return new AiJobAcceptedDto(pending);
        }

        var job = AiJob.QueueCohortAnalysis(owned.TeacherId, testId, automatic: false, await LanguageAsync(cancellationToken),
            time.GetUtcNow());
        return await QueueAsync(job, cancellationToken);
    }

    private async Task<AiJobAcceptedDto> QueueAsync(AiJob job, CancellationToken cancellationToken)
    {
        audit.Add(AuditActions.AiAnalysisRequested, nameof(AiJob), job.Id.ToString(),
            new { Type = job.Type.ToString(), job.TestId, job.TargetId });
        return new AiJobAcceptedDto(await registry.AddAsync(job, cancellationToken));
    }

    private Task<ContentLanguage> LanguageAsync(CancellationToken cancellationToken)
    {
        var teacherId = owned.TeacherId;
        return db.Users.Where(u => u.Id == teacherId).Select(u => u.PreferredLanguage).SingleAsync(cancellationToken);
    }
}
