using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;

namespace ApecShield.Infrastructure.Exam;

/// <summary>Default when no real-time transport is registered (the API host replaces it with the SignalR notifier).</summary>
internal sealed class NullExamNotifier : IExamNotifier
{
    public Task AttemptTerminatedAsync(Guid attemptId, AttemptStatus status, string code, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task WarningAsync(Guid attemptId, ViolationType type, int warningsLeft, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task TimeAdjustedAsync(Guid attemptId, DateTimeOffset deadlineAt, CancellationToken cancellationToken) =>
        Task.CompletedTask;

    public Task ForceSubmitAsync(Guid attemptId, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task QuestionExpiredAsync(Guid attemptId, int position, CancellationToken cancellationToken) => Task.CompletedTask;

    public Task SessionPausedAsync(Guid attemptId, bool paused, DateTimeOffset deadlineAt, int remainingSeconds, string? reason,
        CancellationToken cancellationToken) => Task.CompletedTask;
}
