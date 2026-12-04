using ApecShield.Application.Features.Sessions;
using ApecShield.Domain.Sessions;

namespace ApecShield.Infrastructure.Exam;

/// <summary>Default when no lobby hub runs in this process: pushes are dropped (the lobby page also polls).</summary>
internal sealed class NullLobbyNotifier : ILobbyNotifier
{
    public Task SessionChangedAsync(Guid sessionId, ExamSessionStatus status, bool isPaused, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task KickedAsync(Guid sessionId, Guid studentId, CancellationToken cancellationToken) => Task.CompletedTask;
}
