using ApecShield.Domain.Ai;
using ApecShield.Infrastructure.Ai.Background;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Configurations;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai;

/// <summary>
/// Saves a new job and hands it to the dispatcher. One pending job per (type, target): an existing pending job is
/// returned instead (the filtered unique index <see cref="AiJobConfiguration.PendingTargetIndex"/> settles races).
/// </summary>
internal sealed class AiJobRegistry(ApecShieldDbContext db, AiDispatchQueue queue)
{
    public Task<Guid?> PendingAsync(AiJobType type, Guid targetId, CancellationToken cancellationToken) =>
        db.AiJobs.Where(j => j.Type == type && j.TargetId == targetId
                && (j.Status == AiJobStatus.Queued || j.Status == AiJobStatus.Processing))
            .Select(j => (Guid?)j.Id).FirstOrDefaultAsync(cancellationToken);

    /// <summary>Saves the job together with any other pending changes (e.g. its audit record).</summary>
    /// <returns>The new job's id, or the id of the pending job that already exists for the same target.</returns>
    public async Task<Guid> AddAsync(AiJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        db.AiJobs.Add(job);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex, AiJobConfiguration.PendingTargetIndex))
        {
            db.ChangeTracker.Clear();
            return await PendingAsync(job.Type, job.TargetId!.Value, cancellationToken) ?? throw new InvalidOperationException(
                "A pending AI job blocked the insert but could not be found.", ex);
        }

        queue.Enqueue(job.Id);
        return job.Id;
    }
}
