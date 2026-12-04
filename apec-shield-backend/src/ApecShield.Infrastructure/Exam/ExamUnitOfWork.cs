using ApecShield.Infrastructure.Persistence;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// One state change of the exam engine: a retriable transaction (optionally holding the attempt's row
/// lock) that saves once, with real-time pushes sent only after the commit. Shared by the student
/// exam service and the teacher's live controls.
/// </summary>
internal sealed class ExamUnitOfWork(ApecShieldDbContext db, ExamPushes pushes)
{
    public Task<T> LockedAsync<T>(Guid attemptId, Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken) =>
        RunAsync(async ct =>
        {
            await ExamTransactions.LockAttemptAsync(db, attemptId, ct);
            return await work(ct);
        }, cancellationToken);

    public async Task<T> RunAsync<T>(Func<CancellationToken, Task<T>> work, CancellationToken cancellationToken)
    {
        var result = await ExamTransactions.RunAsync(db, async ct =>
        {
            pushes.Reset();
            var value = await work(ct);
            await db.SaveChangesAsync(ct);
            return value;
        }, cancellationToken);
        await pushes.FlushAsync(cancellationToken);
        return result;
    }
}
