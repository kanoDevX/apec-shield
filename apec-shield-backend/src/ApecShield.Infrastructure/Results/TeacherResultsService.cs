using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Content;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Results;

/// <summary>
/// Results, review and grading of the teacher's own tests. Grading commands lock the attempt row (the
/// same lock the exam engine uses), so a manual grade never races an auto-submit or a second grader.
/// </summary>
internal sealed class TeacherResultsService(
    OwnedContent ownedTests,
    OwnedAttempts owned,
    TestResultsReader results,
    AttemptReviewReader review,
    AttemptGradingCommands commands,
    IAuditLogger audit) : ITeacherResultsService
{
    public async Task<Result<TestResultsDto>> ListAsync(Guid testId, TestResultsQuery query, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(query);
        var source = await results.LoadAsync(testId, cancellationToken);
        return source is null ? ResultsErrors.TestNotFound : TestResultsReader.Page(source, query);
    }

    /// <summary>The review of another person's attempt; every view is audited (F19).</summary>
    public async Task<Result<AttemptDetailDto>> GetAttemptAsync(Guid attemptId, CancellationToken cancellationToken)
    {
        var detail = await LoadAsync(attemptId, cancellationToken);
        if (detail.IsSuccess)
        {
            await audit.WriteAsync(AuditActions.ResultViewed, "Attempt", attemptId.ToString(), cancellationToken: cancellationToken);
        }

        return detail;
    }

    private async Task<Result<AttemptDetailDto>> LoadAsync(Guid attemptId, CancellationToken cancellationToken) =>
        await review.LoadAsync(attemptId, cancellationToken) is { } detail ? detail : ResultsErrors.AttemptNotFound;

    public async Task<Result<AttemptDetailDto>> GradeAsync(Guid attemptId, GradeAttemptRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var graded = await commands.GradeAsync(attemptId, request, cancellationToken);
        return graded.IsSuccess ? await LoadAsync(attemptId, cancellationToken) : graded.Error;
    }

    public Task<Result<IntegrityReportDto>> SetVerdictAsync(Guid attemptId, IntegrityVerdictRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        return commands.SetVerdictAsync(attemptId, request, cancellationToken);
    }

    public async Task<Result<RegradeResultDto>> RegradeAsync(Guid testId, CancellationToken cancellationToken)
    {
        if (!await ownedTests.Tests().AnyAsync(t => t.Id == testId, cancellationToken))
        {
            return ResultsErrors.TestNotFound;
        }

        var ids = await owned.Query()
            .Where(a => a.TestId == testId && AttemptStatusRules.Finished.Contains(a.Status))
            .Select(a => a.Id)
            .ToListAsync(cancellationToken);
        var changed = 0;
        foreach (var id in ids)
        {
            if (await commands.RegradeOneAsync(id, cancellationToken))
            {
                changed++;
            }
        }

        await commands.AuditRegradeAsync(testId, ids.Count, changed, cancellationToken);
        return new RegradeResultDto(ids.Count, changed);
    }
}
