using ApecShield.Application.Features.Settings;
using ApecShield.Infrastructure.Compliance;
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
/// Periods come from the <c>Retention.*</c> system settings (F19): exam evidence 3 years, notifications 180 days,
/// deactivated accounts anonymised after 5 years; processed outbox messages go after 7 days, dead letters after 30.
/// </summary>
public sealed class DataRetentionJob(IServiceScopeFactory scopes, IOptions<RetentionOptions> options, ISystemSettings systemSettings,
    TimeProvider time)
{
    private const int OutboxDays = 7;
    private const int DeadLetterDays = 30;
    private const int AccountsPerRun = 200;

    public async Task<RetentionResult> RunAsync(CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var now = time.GetUtcNow();
        var evidenceYears = await systemSettings.GetIntAsync(SettingKeys.RetentionExamEvidenceYears, cancellationToken)
            ?? settings.ExamEvidenceYears;
        var evidenceCutoff = now.AddYears(-evidenceYears);
        var tokenCutoff = now.AddDays(-settings.RefreshTokenDaysAfterExpiry);

        var violations = await PurgeAsync(db => db.ViolationEvents.Where(v => v.ServerTimestamp < evidenceCutoff)
            .OrderBy(v => v.ServerTimestamp).Take(settings.BatchSize), cancellationToken);
        var visits = await PurgeAsync(db => db.QuestionVisits.Where(v => v.EnteredAt < evidenceCutoff)
            .OrderBy(v => v.EnteredAt).Take(settings.BatchSize), cancellationToken);
        var tokens = await PurgeAsync(db => db.RefreshTokens.Where(t => t.ExpiresAt < tokenCutoff)
            .OrderBy(t => t.ExpiresAt).Take(settings.BatchSize), cancellationToken);
        var documents = await ExpireDocumentsAsync(now, cancellationToken);
        return new RetentionResult(violations, visits, tokens, documents)
        {
            Notifications = await PurgeNotificationsAsync(now, cancellationToken),
            OutboxMessages = await PurgeOutboxAsync(now, cancellationToken),
            DataExports = await ExpireExportsAsync(now, cancellationToken),
            AnonymisedAccounts = await AnonymiseDeactivatedAsync(now, cancellationToken),
        };
    }

    private async Task<int> PurgeNotificationsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var days = await systemSettings.GetIntAsync(SettingKeys.RetentionNotificationDays, cancellationToken) ?? 180;
        var cutoff = now.AddDays(-days);
        var size = options.Value.BatchSize;
        var notifications = await PurgeAsync(db => db.Notifications.Where(n => n.CreatedAt < cutoff).OrderBy(n => n.CreatedAt).Take(size),
            cancellationToken);
        var deliveries = await PurgeAsync(db => db.NotificationDeliveries.Where(d => d.DeliveredAt < cutoff).OrderBy(d => d.DeliveredAt)
            .Take(size), cancellationToken);
        return notifications + deliveries;
    }

    private async Task<int> PurgeOutboxAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var processed = now.AddDays(-OutboxDays);
        var dead = now.AddDays(-DeadLetterDays);
        var size = options.Value.BatchSize;
        return await PurgeAsync(db => db.OutboxMessages.Where(m => m.ProcessedAt < processed || m.DeadLetteredAt < dead)
            .OrderBy(m => m.OccurredAt).Take(size), cancellationToken);
    }

    /// <summary>Drops export zips that were not downloaded within 24 hours.</summary>
    private async Task<int> ExpireExportsAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
        return await db.DataRequests.Where(r => r.DownloadExpiresAt <= now && r.ExportContent != null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ExportContent, (byte[]?)null), cancellationToken);
    }

    private async Task<int> AnonymiseDeactivatedAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var years = await systemSettings.GetIntAsync(SettingKeys.RetentionDeactivatedAccountYears, cancellationToken) ?? 5;
        var cutoff = now.AddYears(-years);
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
        var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
        var due = await db.Users.Where(u => !u.IsActive && u.AnonymisedAt == null && u.DeactivatedAt < cutoff)
            .OrderBy(u => u.DeactivatedAt).Take(AccountsPerRun).Select(u => u.Id).ToListAsync(cancellationToken);
        var eraser = scope.ServiceProvider.GetRequiredService<AccountEraser>();
        foreach (var id in due)
        {
            await eraser.AnonymiseAsync(id, cancellationToken);
        }

        return due.Count;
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
