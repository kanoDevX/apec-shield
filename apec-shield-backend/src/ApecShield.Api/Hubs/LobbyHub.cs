using ApecShield.Api.Security;
using ApecShield.Application.Features.Sessions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ApecShield.Api.Hubs;

/// <summary>
/// <c>/hubs/lobby</c> — a student waiting in a classroom session (F07). The student joins the session's group only
/// as an active participant (after <c>POST /me/sessions/join</c>); any other id is refused. Every connection also
/// joins the student's own group, which receives <c>Kicked</c>.
/// </summary>
[Authorize(Policy = AuthPolicies.StudentOnly)]
internal sealed class LobbyHub(IServiceScopeFactory scopes) : Hub<ILobbyClient>
{
    public const string Path = "/hubs/lobby";

    public static string GroupFor(Guid sessionId) => $"session:{sessionId:N}";

    public static string StudentGroupFor(Guid sessionId, Guid studentId) => $"session:{sessionId:N}:{studentId:N}";

    /// <summary>Subscribes to a session the caller sits in. Returns <c>false</c> for any other id.</summary>
    public async Task<bool> JoinSession(Guid sessionId)
    {
        var studentId = Context.User?.UserId();
        if (studentId is null || sessionId == Guid.Empty)
        {
            return false;
        }

        await using var scope = scopes.CreateAsyncScope();
        var sessions = scope.ServiceProvider.GetRequiredService<IStudentSessionService>();
        if (!await sessions.IsParticipantAsync(studentId.Value, sessionId, Context.ConnectionAborted))
        {
            return false;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(sessionId), Context.ConnectionAborted);
        await Groups.AddToGroupAsync(Context.ConnectionId, StudentGroupFor(sessionId, studentId.Value), Context.ConnectionAborted);
        return true;
    }

    public Task LeaveSession(Guid sessionId) =>
        Groups.RemoveFromGroupAsync(Context.ConnectionId, GroupFor(sessionId), Context.ConnectionAborted);
}
