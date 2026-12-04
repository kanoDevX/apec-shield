using ApecShield.Domain.Sessions;

namespace ApecShield.Application.Features.Sessions;

/// <summary>Server → student lobby pushes (implemented by the SignalR lobby hub).</summary>
public interface ILobbyNotifier
{
    /// <summary>The session changed (started, paused, resumed, closed): the client reloads it and, once running, starts.</summary>
    Task SessionChangedAsync(Guid sessionId, ExamSessionStatus status, bool isPaused, CancellationToken cancellationToken);

    Task KickedAsync(Guid sessionId, Guid studentId, CancellationToken cancellationToken);
}
