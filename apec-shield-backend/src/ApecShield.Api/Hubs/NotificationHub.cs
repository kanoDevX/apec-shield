using ApecShield.Api.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;

namespace ApecShield.Api.Hubs;

/// <summary>
/// <c>/hubs/notifications</c> — real-time notification centre for every signed-in user (F16). A connection joins only
/// the caller's own group; there is nothing to subscribe to, so no id can be guessed.
/// </summary>
[Authorize(Policy = AuthPolicies.FullSession)]
internal sealed class NotificationHub : Hub<INotificationClient>
{
    public const string Path = "/hubs/notifications";

    public static string GroupFor(Guid userId) => $"user:{userId:N}";

    public override async Task OnConnectedAsync()
    {
        if (Context.User?.UserId() is { } userId)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, GroupFor(userId), Context.ConnectionAborted);
        }

        await base.OnConnectedAsync();
    }
}
