using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Retention;

/// <summary>
/// Deletes data past its retention period in batches, under the System session (row-level security allows
/// deletion of exam evidence only to System). Attempts, answers, scores and the audit log are never purged here.
/// </summary>
public sealed class DataRetentionJob(IServiceScopeFactory scopes, IOptions<RetentionOptions> options, TimeProvider time)
{
    public async Task<RetentionResult> RunAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = time.GetUtcNow();
        var evidenceCutoff = now.AddYears(-settings.ExamEvidenceYears);
        var tokenCutoff = now.AddDays(-settings.RefreshTokenDaysAfterExpiry);

        var violations = await PurgeAsync(db => db.ViolationEvents.Where(v => v.ServerTimestamp < evidenceCutoff)
            .OrderBy(v => v.ServerTimestamp).Take(settings.BatchSize), cancellationToken);
        var visits = await PurgeAsync(db => db.QuestionVisits.Where(v => v.EnteredAt < evidenceCutoff)
            .OrderBy(v => v.EnteredAt).Take(settings.BatchSize), cancellationToken);
        var tokens = await PurgeAsync(db => db.RefreshTokens.Where(t => t.ExpiresAt < tokenCutoff)
            .OrderBy(t => t.ExpiresAt).Take(settings.BatchSize), cancellationToken);
        var documents = await ExpireDocumentsAsync(now, cancellationToken);
        return new RetentionResult(violations, visits, tokens, documents);
    }

    /// <summary>Drops the stored PDF of documents past their 30 days (F12); the record and its hash are kept.</summary>
    private async Task<int> ExpireDocumentsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
        return await db.IssuedDocuments.Where(d => d.ExpiresAt <= now && d.Content != null)
            .ExecuteUpdateAsync(s => s.SetProperty(d => d.Content, (byte[]?)null), cancellationToken);
    }

    private async Task<int> PurgeAsync<T>(Func<ApecShieldDbContext, IQueryable<T>> batch, CancellationToken cancellationToken)
        where T : class
    {
        var total = 0;
        int deleted;
        do
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
            var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
            deleted = await batch(db).ExecuteDeleteAsync(cancellationToken);
            total += deleted;
        }
        while (deleted == options.Value.BatchSize);

        return total;
    }
}
