using System.Text.Json;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Common.Text;
using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Exam;

/// <summary>Submit, violation reports (client and server-detected), hub connection checks and heartbeats.</summary>
internal sealed class ExamEvents(
    ApecShieldDbContext db,
    ExamSessionGate gate,
    IViolationPolicy policy,
    AttemptFinalizer finalizer,
    IRichTextSanitizer sanitizer,
    ExamClock clock)
{
    /// <summary>Heartbeat-derived reports are skipped when the client reported the same event this recently.</summary>
    private static readonly TimeSpan ReportedRecently = TimeSpan.FromSeconds(15);

    public async Task<Result<SubmitResultDto>> SubmitAsync(Guid attemptId, ExamCaller caller, CancellationToken cancellationToken)
    {
        var opened = await gate.OpenAsync(attemptId, caller, requireInProgress: false, cancellationToken);
        if (!opened.IsSuccess)
        {
            return opened.Error;
        }

        var (attempt, test) = opened.Value;
        var now = clock.Now;
        if (attempt.Status == AttemptStatus.InProgress)
        {
            var ending = clock.IsPastDeadline(attempt, now) ? AttemptEnding.Timeout : AttemptEnding.Submit;
            await finalizer.FinishAsync(attempt, ending, now, violation: null, cancellationToken);
        }
        else if (attempt.Status is not (AttemptStatus.Submitted or AttemptStatus.AutoSubmittedTimeout))
        {
            return ExamErrors.NotInProgress;
        }

        // Submitting twice (retry after a lost response) returns the same result.
        var visible = test.ResultVisibility != ResultVisibility.Hidden;
        return new SubmitResultDto(
            attempt.Id,
            attempt.Status,
            attempt.SubmittedAt ?? now,
            test.ResultVisibility,
            attempt.GradingStatus == GradingStatus.PendingManual,
            visible ? attempt.Score : null,
            visible ? attempt.MaxScore : null,
            visible ? attempt.Percent : null);
    }

    public async Task<Result<ViolationOutcomeDto>> ReportAsync(Guid attemptId, ReportViolationRequest request, ExamCaller caller,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (ParseClientType(request.Type) is not { } type)
        {
            return ExamErrors.ViolationTypeUnknown;
        }

        var opened = await gate.OpenAsync(attemptId, caller, requireInProgress: false, cancellationToken);
        if (!opened.IsSuccess)
        {
            return opened.Error;
        }

        var (attempt, test) = opened.Value;
        var now = clock.Now;
        if (attempt.Status == AttemptStatus.InProgress && now > attempt.DeadlineAt)
        {
            // Time is up: leaving the page after the deadline is not cheating, the attempt simply ends.
            await finalizer.FinishAsync(attempt, AttemptEnding.Timeout, now, violation: null, cancellationToken);
        }

        var report = new ViolationReport(type, request.ClientTimestamp, request.DurationMs, Details(request.Details));
        return await policy.ApplyAsync(attempt, test.AntiCheat, report, cancellationToken);
    }

    public async Task<Result<ViolationOutcomeDto>> RecordServerAsync(Guid attemptId, ViolationType type, object? details,
        ExamCaller caller, CancellationToken cancellationToken)
    {
        var opened = await gate.OpenAsync(attemptId, caller, requireInProgress: false, cancellationToken);
        if (!opened.IsSuccess)
        {
            return opened.Error;
        }

        var (attempt, test) = opened.Value;
        var since = clock.Now - ReportedRecently;
        if (type is ViolationType.TabHidden or ViolationType.FullscreenExit
            && await db.ViolationEvents.AnyAsync(v => v.AttemptId == attempt.Id && v.Type == type && v.ServerTimestamp >= since,
                cancellationToken))
        {
            return new ViolationOutcomeDto(ViolationAction.Logged, attempt.Status, 0);
        }

        var json = details is null ? null : JsonSerializer.Serialize(details);
        return await policy.ApplyAsync(attempt, test.AntiCheat, new ViolationReport(type, DetailsJson: json), cancellationToken);
    }

    public async Task<Result<ExamConnectionInfo>> VerifyConnectionAsync(Guid attemptId, ExamCaller caller,
        CancellationToken cancellationToken)
    {
        var opened = await gate.OpenAsync(attemptId, caller, requireInProgress: true, cancellationToken);
        if (!opened.IsSuccess)
        {
            return opened.Error;
        }

        var (attempt, test) = opened.Value;
        if (clock.IsPastDeadline(attempt, clock.Now))
        {
            return ExamErrors.DeadlinePassed;
        }

        return new ExamConnectionInfo(attempt.Id, test.AntiCheat.RequireFullscreen, test.AntiCheat.HeartbeatTimeoutSeconds,
            attempt.DeadlineAt, test.Id);
    }

    public Task PersistHeartbeatAsync(Guid attemptId, DateTimeOffset at, CancellationToken cancellationToken) =>
        db.Attempts
            .Where(a => a.Id == attemptId && a.Status == AttemptStatus.InProgress
                && (a.LastHeartbeatAt == null || a.LastHeartbeatAt < at))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.LastHeartbeatAt, at), cancellationToken);

    /// <summary>Only names of client-reportable types are accepted (no numbers, no server-detected types).</summary>
    private static ViolationType? ParseClientType(string? value) =>
        !string.IsNullOrEmpty(value) && value.All(char.IsAsciiLetter)
        && Enum.TryParse<ViolationType>(value, ignoreCase: false, out var type)
        && ExamRules.ClientReportable.Contains(type)
            ? type
            : null;

    /// <summary>Free-text details: HTML stripped, at most 1 KB, stored as JSON.</summary>
    private string? Details(string? details)
    {
        if (string.IsNullOrWhiteSpace(details))
        {
            return null;
        }

        var text = sanitizer.ToPlainText(details).Trim();
        if (text.Length > ReportViolationRequest.MaxDetailsLength)
        {
            text = text[..ReportViolationRequest.MaxDetailsLength];
        }

        return text.Length == 0 ? null : JsonSerializer.Serialize(new { note = text });
    }
}
