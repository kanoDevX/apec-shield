using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Compliance;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Persistence.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ApecShield.Infrastructure.Compliance.Legal;

/// <summary>
/// At start-up: seeds the draft legal texts (version 1 in en/ru/kk) for every kind that has no text yet, and logs a
/// warning while required business details (spec §14 #16) are empty.
/// </summary>
internal sealed partial class LegalStartupService(IServiceScopeFactory scopes, TimeProvider time, ILogger<LegalStartupService> logger)
    : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            scope.ServiceProvider.GetRequiredService<SystemSessionScope>().Activate();
            var db = scope.ServiceProvider.GetRequiredService<ApecShieldDbContext>();
            var seeded = await SeedTemplatesAsync(db, time, stoppingToken);
            if (seeded > 0)
            {
                LogTemplatesSeeded(logger, seeded);
            }

            var missing = await MissingBusinessDetailsAsync(scope.ServiceProvider.GetRequiredService<ISystemSettings>(), stoppingToken);
            if (missing.Count > 0)
            {
                LogBusinessDetailsMissing(logger, string.Join(", ", missing));
            }
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            LogStartupFailed(logger, ex);
        }
    }

    /// <summary>Adds version 1 drafts for kinds without any text. Returns the number of texts added.</summary>
    public static async Task<int> SeedTemplatesAsync(ApecShieldDbContext db, TimeProvider time, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(time);
        var present = await db.LegalDocuments.Select(d => d.Kind).Distinct().ToListAsync(cancellationToken);
        var added = 0;
        foreach (var kind in Enum.GetValues<LegalDocumentKind>().Except(present))
        {
            foreach (var language in LegalTemplates.Languages)
            {
                var (title, body) = LegalTemplates.Load(kind, language);
                db.LegalDocuments.Add(LegalDocument.Create(kind, 1, language, title, body, by: null, time.GetUtcNow(), isTemplate: true));
                added++;
            }
        }

        if (added > 0)
        {
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                return 0; // another instance seeded them at the same time
            }
        }

        return added;
    }

    public static async Task<IReadOnlyList<string>> MissingBusinessDetailsAsync(ISystemSettings settings, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var missing = new List<string>();
        foreach (var key in SettingKeys.RequiredBusinessDetails)
        {
            if ((await settings.GetAsync(key, cancellationToken)).Length == 0)
            {
                missing.Add(key);
            }
        }

        return missing;
    }

    [LoggerMessage(EventId = 3201, Level = LogLevel.Information,
        Message = "Seeded {Count} draft legal texts. Have them reviewed by the college's lawyer before publishing.")]
    private static partial void LogTemplatesSeeded(ILogger logger, int count);

    [LoggerMessage(EventId = 3202, Level = LogLevel.Warning,
        Message = "Business details are not configured yet (Admin → settings): {Keys}. They are shown on /about and in legal texts.")]
    private static partial void LogBusinessDetailsMissing(ILogger logger, string keys);

    [LoggerMessage(EventId = 3203, Level = LogLevel.Warning, Message = "Legal start-up checks failed")]
    private static partial void LogStartupFailed(ILogger logger, Exception exception);
}
