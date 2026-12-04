using ApecShield.Api.Security;
using ApecShield.Application.Features.Exam;
using ApecShield.Application.Features.Monitoring;
using ApecShield.Domain.Attempts;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ApecShield.Api.Hubs;

/// <summary>
/// <c>/hubs/exam?attemptId=…&amp;tabId=…</c> — one connection per running attempt (spec §6.3.3).
/// The connection is accepted only for the Student owning the attempt with a valid <c>as_exam</c>
/// cookie while the attempt is in progress. A second connection from another tab or device is a
/// <c>MultipleSessions</c> violation and the older connection is aborted; a reconnect of the same tab
/// silently replaces it. Heartbeats are cross-checked against the reported events. A disconnect
/// starts no special timer: the heartbeat watchdog ends the attempt once the test's timeout passes.
/// </summary>
[Authorize(Policy = AuthPolicies.StudentOnly)]
internal sealed partial class ExamHub(
    IExamConnectionRegistry registry,
    IServiceScopeFactory scopes,
    ExamCallerFactory callers,
    IMonitorNotifier monitor,
    TimeProvider time,
    ILogger<ExamHub> logger) : Hub<IExamClient>
{
    public const string Path = "/hubs/exam";
    public const string AttemptQuery = "attemptId";
    public const string TabQuery = "tabId";
    private const string AttemptKey = "exam.attempt";
    private const string CallerKey = "exam.caller";
    private const string TestKey = "exam.test";
    private static readonly TimeSpan MaxPersistInterval = TimeSpan.FromSeconds(30);

    public static string GroupFor(Guid attemptId) => $"attempt:{attemptId:N}";

    public override async Task OnConnectedAsync()
    {
        var http = Context.GetHttpContext();
        if (http is null || !Guid.TryParse(http.Request.Query[AttemptQuery].ToString(), out var attemptId))
        {
            Context.Abort();
            return;
        }

        var caller = callers.Create(http, attemptId);
        var verified = await WithExamAsync((exam, ct) => exam.VerifyConnectionAsync(attemptId, caller, ct));
        if (!verified.IsSuccess)
        {
            LogRejected(logger, attemptId, verified.Error.Code);
            Context.Abort();
            return;
        }

        Context.Items[AttemptKey] = attemptId;
        Context.Items[CallerKey] = caller;
        Context.Items[TestKey] = verified.Value.TestId;
        await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(attemptId));

        var tab = http.Request.Query[TabQuery].ToString();
        var timeout = TimeSpan.FromSeconds(verified.Value.HeartbeatTimeoutSeconds);
        var connection = new ExamConnection(attemptId, Context.ConnectionId, tab is { Length: > 0 and <= 64 } ? tab : Context.ConnectionId,
            Context, verified.Value.RequireFullscreen, timeout / 2 < MaxPersistInterval ? timeout / 2 : MaxPersistInterval,
            time.GetUtcNow());
        var previous = registry.Register(connection, time.GetUtcNow());
        if (previous is not null)
        {
            if (!string.Equals(previous.TabId, connection.TabId, StringComparison.Ordinal))
            {
                await WithExamAsync((exam, ct) => exam.RecordServerViolationAsync(attemptId, ViolationType.MultipleSessions,
                    new { source = "hub", connections = 2 }, caller, ct));
            }

            previous.Abort();
        }

        await NotifyMonitorAsync(verified.Value.TestId, attemptId, online: true);
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        if (Context.Items.TryGetValue(AttemptKey, out var value) && value is Guid attemptId
            && registry.Unregister(attemptId, Context.ConnectionId)
            && Context.Items.TryGetValue(TestKey, out var test) && test is Guid testId)
        {
            await NotifyMonitorAsync(testId, attemptId, online: false);
        }

        await base.OnDisconnectedAsync(exception);
    }

    /// <summary>Client → server every few seconds.</summary>
    public async Task Heartbeat(HeartbeatDto beat)
    {
        ArgumentNullException.ThrowIfNull(beat);
        if (!TryGetSession(out var attemptId, out var caller))
        {
            return;
        }

        var now = time.GetUtcNow();
        var check = registry.Heartbeat(attemptId, Context.ConnectionId, beat, now);
        if (!check.Accepted)
        {
            return;
        }

        foreach (var type in check.Detected)
        {
            await WithExamAsync((exam, ct) => exam.RecordServerViolationAsync(attemptId, type, new { source = "heartbeat" }, caller, ct));
        }

        if (check.ClockDrift)
        {
            await WithExamAsync((exam, ct) => exam.RecordServerViolationAsync(attemptId, ViolationType.ClockDrift,
                new { source = "heartbeat", driftSeconds = (int)((beat.ClientTime ?? now) - now).TotalSeconds }, caller, ct));
        }

        if (check.PersistDue)
        {
            await WithExamAsync(async (exam, ct) =>
            {
                await exam.PersistHeartbeatAsync(attemptId, now, ct);
                return true;
            });
        }
    }

    /// <summary>Same as <c>POST /me/attempts/{id}/violations</c>, with lower latency.</summary>
    public async Task<ViolationOutcomeDto?> ReportViolation(ReportViolationRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!TryGetSession(out var attemptId, out var caller)
            || request.Details is { Length: > ReportViolationRequest.MaxDetailsLength })
        {
            return null;
        }

        if (Enum.TryParse<ViolationType>(request.Type, ignoreCase: false, out var type))
        {
            registry.Acknowledge(attemptId, type);
        }

        var result = await WithExamAsync((exam, ct) => exam.ReportViolationAsync(attemptId, request, caller, ct));
        return result.IsSuccess ? result.Value : null;
    }

    /// <summary>Tells the teacher's monitor; a failed push never affects the exam connection.</summary>
    private async Task NotifyMonitorAsync(Guid testId, Guid attemptId, bool online)
    {
        try
        {
            await monitor.HeartbeatStateAsync(testId, new HeartbeatStateMessage(attemptId, online, time.GetUtcNow()),
                CancellationToken.None);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogMonitorPushFailed(logger, ex);
        }
    }

    private bool TryGetSession(out Guid attemptId, out ExamCaller caller)
    {
        if (Context.Items.TryGetValue(AttemptKey, out var id) && id is Guid attempt
            && Context.Items.TryGetValue(CallerKey, out var stored) && stored is ExamCaller known)
        {
            attemptId = attempt;
            caller = known;
            return true;
        }

        attemptId = Guid.Empty;
        caller = null!;
        return false;
    }

    /// <summary>
    /// Hub calls run in their own scope with the system database identity: the exam service filters by
    /// the student id from the access token explicitly, so row-level security is not needed here.
    /// </summary>
    private async Task<T> WithExamAsync<T>(Func<IExamService, CancellationToken, Task<T>> work)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        return await work(scope.ServiceProvider.GetRequiredService<IExamService>(), Context.ConnectionAborted);
    }

    [LoggerMessage(Level = LogLevel.Warning, Message = "Monitor push from the exam hub failed")]
    private static partial void LogMonitorPushFailed(ILogger logger, Exception exception);

    [LoggerMessage(Level = LogLevel.Information, Message = "Exam hub connection for attempt {AttemptId} rejected: {Code}")]
    private static partial void LogRejected(ILogger logger, Guid attemptId, string code);
}
