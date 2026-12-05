using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Settings;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.FeatureManagement;

namespace ApecShield.Infrastructure.Settings;

/// <inheritdoc cref="IFeatureFlagService"/>
internal sealed class FeatureFlagService(
    IFeatureManager features,
    ApecShieldDbContext db,
    SettingsCache cache,
    ICurrentUser currentUser,
    IAuditLogger audit,
    TimeProvider time) : IFeatureFlagService
{
    public const string NotFoundCode = "FEATURE_NOT_FOUND";

    public async Task<bool> IsEnabledAsync(string name, CancellationToken cancellationToken) =>
        FeatureNames.Defaults.ContainsKey(name) && await features.IsEnabledAsync(name, cancellationToken);

    public async Task<IReadOnlyList<string>> EnabledAsync(CancellationToken cancellationToken)
    {
        var enabled = new List<string>();
        foreach (var name in FeatureNames.Defaults.Keys)
        {
            if (await features.IsEnabledAsync(name, cancellationToken))
            {
                enabled.Add(name);
            }
        }

        return enabled;
    }

    public async Task<IReadOnlyList<FeatureFlagDto>> ListAsync(CancellationToken cancellationToken)
    {
        var stored = await db.FeatureFlags.AsNoTracking().ToDictionaryAsync(f => f.Name, StringComparer.Ordinal, cancellationToken);
        return FeatureNames.Defaults.Select(d => ToDto(d.Key, stored.GetValueOrDefault(d.Key))).ToList();
    }

    public async Task<Result<FeatureFlagDto>> SetAsync(string name, UpdateFeatureFlagRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (!FeatureNames.Defaults.ContainsKey(name))
        {
            return Error.NotFound(NotFoundCode);
        }

        var row = await db.FeatureFlags.SingleOrDefaultAsync(f => f.Name == name, cancellationToken);
        var before = row?.Enabled ?? FeatureNames.Defaults[name];
        if (row is null)
        {
            row = FeatureFlag.Create(name, request.Enabled, currentUser.UserId, time.GetUtcNow());
            db.FeatureFlags.Add(row);
        }
        else
        {
            row.Set(request.Enabled, currentUser.UserId, time.GetUtcNow());
        }

        audit.Add(AuditActions.FeatureFlagChanged, "FeatureFlag", name, new { before, after = request.Enabled });
        await db.SaveChangesAsync(cancellationToken);
        cache.Invalidate();
        return ToDto(name, row);
    }

    private static FeatureFlagDto ToDto(string name, FeatureFlag? row) =>
        new(name, row?.Enabled ?? FeatureNames.Defaults[name], FeatureNames.Defaults[name], row?.UpdatedAt);
}
