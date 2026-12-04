using ApecShield.Application.Features.Sessions;
using ApecShield.Domain.Sessions;
using Microsoft.AspNetCore.SignalR;

namespace ApecShield.Api.Hubs;

/// <summary><see cref="ILobbyNotifier"/> over the lobby hub.</summary>
internal sealed class SignalRLobbyNotifier(IHubContext<LobbyHub, ILobbyClient> hub) : ILobbyNotifier
{
    public Task SessionChangedAsync(Guid sessionId, ExamSessionStatus status, bool isPaused, CancellationToken cancellationToken) =>
        hub.Clients.Group(LobbyHub.GroupFor(sessionId)).SessionChanged(new LobbySessionMessage(sessionId, status, isPaused));

    public Task KickedAsync(Guid sessionId, Guid studentId, CancellationToken cancellationToken) =>
        hub.Clients.Group(LobbyHub.StudentGroupFor(sessionId, studentId)).Kicked(sessionId);
}
