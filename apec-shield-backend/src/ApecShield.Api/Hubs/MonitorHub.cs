using ApecShield.Api.Security;
using ApecShield.Application.Features.Monitoring;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ApecShield.Api.Hubs;

/// <summary>
/// <c>/hubs/monitor</c> — the teacher's live view of a test. Teacher full session (MFA) only; a teacher
/// joins a test's group only after the ownership check, so a foreign test id is simply refused.
/// Messages are deltas; the client loads the snapshot from <c>GET /tests/{id}/live</c> first. Every connection
/// also joins its teacher's own group for <c>AiJobCompleted</c>.
/// </summary>
[Authorize(Policy = AuthPolicies.TeacherOnly)]
internal sealed class MonitorHub(IServiceScopeFactory scopes) : Hub<IMonitorClient>
{
    public const string Path = "/hubs/monitor";

    public static string GroupFor(Guid testId) => $"test:{testId:N}";

    /// <summary>All connections of one teacher (AI job notifications).</summary>
    public static string TeacherGroupFor(Guid teacherId) => $"teacher:{teacherId:N}";

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.UserId() is { } teacherId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, TeacherGroupFor(teacherId), Context.ConnectionAborted);
        }

        await base.OnConnectedAsync();
    }

    /// <summary>Subscribes to a test the caller owns. Returns <c>false</c> for any other id.</summary>
    public async Task<bool> JoinTest(Guid testId)
    {
        var teacherId = Context.User?.UserId();
        if (teacherId is null || testId == Guid.Empty)
        {
            return false;
        }

        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        var monitor = scope.ServiceProvider.GetRequiredService<ILiveMonitorService>();
        if (!await monitor.CanMonitorAsync(teacherId.Value, testId, Context.ConnectionAborted))
        {
            return false;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(testId), Context.ConnectionAborted);
        return true;
    }

    public Task LeaveTest(Guid testId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupFor(testId), Context.ConnectionAborted);
}
