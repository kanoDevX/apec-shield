using ApecShield.Application.Features.Monitoring;

namespace ApecShield.Infrastructure.Exam;

/// <summary>Default when no monitor hub runs in this process (workers, tests): pushes are dropped.</summary>
internal sealed class NullMonitorNotifier : IMonitorNotifier
{
    public Task AttemptChangedAsync(Guid testId, LiveAttemptDto attempt, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task ProgressAsync(Guid testId, AttemptProgressMessage progress, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task ViolationAsync(Guid testId, LiveViolationMessage violation, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task AttemptEndedAsync(Guid testId, AttemptEndedMessage ended, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task HeartbeatStateAsync(Guid testId, HeartbeatStateMessage state, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task LobbyChangedAsync(Guid testId, LobbyChangedMessage message, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task AiJobCompletedAsync(Guid teacherId, AiJobCompletedMessage message, CancellationToken cancellationToken) =>
        Task.CompletedTask;
}
