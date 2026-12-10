using ApecShield.Application.Features.Exam;
using ApecShield.Domain.Attempts;
using Microsoft.AspNetCore.SignalR;

namespace ApecShield.Api.Hubs;

/// <summary><see cref="IExamNotifier"/> over the exam hub: messages go to the attempt's group.</summary>
internal sealed class SignalRExamNotifier(IHubContext<ExamHub, IExamClient> hub) : IExamNotifier
{
    public Task AttemptTerminatedAsync(Guid attemptId, AttemptStatus status, string code, CancellationToken cancellationToken) =>
        hub.Clients.Group(ExamHub.GroupFor(attemptId)).AttemptTerminated(new AttemptTerminatedMessage(attemptId, status, code));

    public Task WarningAsync(Guid attemptId, ViolationType type, int warningsLeft, CancellationToken cancellationToken) =>
        hub.Clients.Group(ExamHub.GroupFor(attemptId)).Warning(new ExamWarningMessage(attemptId, type, warningsLeft));

    public Task TimeAdjustedAsync(Guid attemptId, DateTimeOffset deadlineAt, CancellationToken cancellationToken) =>
        hub.Clients.Group(ExamHub.GroupFor(attemptId)).TimeAdjusted(new TimeAdjustedMessage(attemptId, deadlineAt));

    public Task ForceSubmitAsync(Guid attemptId, CancellationToken cancellationToken) =>
        hub.Clients.Group(ExamHub.GroupFor(attemptId)).ForceSubmit();

    public Task QuestionExpiredAsync(Guid attemptId, int position, CancellationToken cancellationToken) =>
        hub.Clients.Group(ExamHub.GroupFor(attemptId)).QuestionExpired(new QuestionExpiredMessage(attemptId, position));

    public Task SessionPausedAsync(Guid attemptId, bool paused, DateTimeOffset deadlineAt, int remainingSeconds, string? reason,
        CancellationToken cancellationToken) =>
        hub.Clients.Group(ExamHub.GroupFor(attemptId))
            .SessionPaused(new SessionPausedMessage(attemptId, paused, deadlineAt, remainingSeconds, reason));
}
