using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Exam;

/// <summary>
/// Runs exam work in one transaction through the retrying execution strategy, and serialises all
/// changes to one attempt with an update lock on its row: answers, views, violations, submit and the
/// background sweeps can never interleave (e.g. an answer saved after a termination committed).
/// </summary>
internal static class ExamTransactions
{
    public static Task<T> RunAsync<T>(ApecShieldDbContext db, Func<CancellationToken, Task<T>> work,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(work);
        return db.Database.CreateExecutionStrategy().ExecuteAsync(async token =>
        {
            db.ChangeTracker.Clear(); // a retried operation starts from a clean unit of work
            await using var transaction = await db.Database.BeginTransactionAsync(token);
            var result = await work(token);
            await transaction.CommitAsync(token);
            return result;
        }, cancellationToken);
    }

    /// <summary>Takes the row lock of the attempt for the current transaction. Returns false when the row is not visible.</summary>
    public static async Task<bool> LockAttemptAsync(ApecShieldDbContext db, Guid attemptId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        var rows = await db.Database
            .SqlQuery<Guid>($"SELECT [Id] AS [Value] FROM [dbo].[Attempts] WITH (UPDLOCK, ROWLOCK) WHERE [Id] = {attemptId}")
            .ToListAsync(cancellationToken);
        return rows.Count == 1;
    }

    /// <summary>Exclusive application lock (transaction-owned), e.g. on test + student while starting an attempt.</summary>
    public static Task AppLockAsync(ApecShieldDbContext db, string resource, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        return db.Database.ExecuteSqlAsync(
            $"""
            DECLARE @result int;
            EXEC @result = sp_getapplock @Resource = {resource}, @LockMode = 'Exclusive', @LockOwner = 'Transaction', @LockTimeout = 15000;
            IF @result < 0 THROW 51000, 'Could not acquire the application lock.', 1;
            """,
            cancellationToken);
    }
}
