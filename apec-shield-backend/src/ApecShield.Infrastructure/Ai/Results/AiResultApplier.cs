using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Integrity;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Ai.Results;

/// <summary>
/// Applies a final status reported by the AI service (callback or polling) to a job, in a system scope.
/// Idempotent: a job that already finished is left unchanged, so a repeated callback creates no second report.
/// </summary>
internal sealed partial class AiResultApplier(
    ApecShieldDbContext db,
    IAiTextSanitizer text,
    AiAssistResults assist,
    AiJobEvents events,
    TimeProvider time,
    ILogger<AiResultApplier> logger)
{
    public const string CompletedStatus = "Completed";
    public const string FailedStatus = "Failed";

    public async Task<AiCallbackOutcome> ApplyAsync(AiJob job, AiCallbackEnvelope envelope, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        ArgumentNullException.ThrowIfNull(envelope);
        if (job.IsFinal)
        {
            return new AiCallbackOutcome(job.Id, job.Status, Changed: false);
        }

        var now = time.GetUtcNow();
        var reports = 0;
        if (string.Equals(envelope.Status, FailedStatus, StringComparison.Ordinal))
        {
            job.Fail(AiResultParser.ErrorCode(envelope.Error?.Code), now);
        }
        else
        {
            var model = AiResultParser.ModelName(envelope.ModelUsed);
            if (envelope.Result is not { } result)
            {
                reports = -1;
            }
            else if (AiAssistResults.Handles(job.Type))
            {
                reports = await assist.CompleteAsync(job, result, model, now, cancellationToken);
            }
            else
            {
                reports = Complete(job, result, model, now);
            }
            if (reports < 0)
            {
                LogInvalid(logger, job.Id, job.Type);
                job.Fail(AiErrors.ResultInvalid, now);
                reports = 0;
            }
        }

        events.Finished(job, reports);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            // Another delivery of the same result won the race; nothing was written twice.
            db.ChangeTracker.Clear();
            var current = await db.AiJobs.AsNoTracking().SingleAsync(j => j.Id == job.Id, cancellationToken);
            return new AiCallbackOutcome(job.Id, current.Status, Changed: false);
        }

        await events.NotifyAsync(job, cancellationToken);
        return new AiCallbackOutcome(job.Id, job.Status, Changed: true);
    }

    /// <returns>The number of reports created, or −1 when the result is invalid.</returns>
    private int Complete(AiJob job, System.Text.Json.JsonElement result, string? model, DateTimeOffset now)
    {
        if (job.Type == AiJobType.QuestionImport)
        {
            if (AiResultParser.ParseImport(result) is not { } draft)
            {
                return -1;
            }

            job.Complete(draft, model, now);
            return 0;
        }

        var map = PseudonymMap.Parse(job.PseudonymMapJson);
        var attemptAnalysis = job.Type == AiJobType.AttemptAnalysis;
        var findings = attemptAnalysis
            ? AiResultParser.ParseAttempt(result, map, text)
            : AiResultParser.ParseCohort(result, map, text);
        if (findings is null || job.TestId is not { } testId)
        {
            return -1;
        }

        var report = IntegrityReport.Create(testId, attemptAnalysis ? job.TargetId : null,
            attemptAnalysis ? IntegrityReportKind.Attempt : IntegrityReportKind.Cohort, findings.RiskScore,
            findings.SignalsJson, findings.Summary, job.Language, model, now).FromJob(job.Id);
        db.IntegrityReports.Add(report);
        job.Complete(findings.SignalsJson, model, now);
        return 1;
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "AI job {JobId} ({Type}) returned an invalid result")]
    private static partial void LogInvalid(ILogger logger, Guid jobId, AiJobType type);
}
