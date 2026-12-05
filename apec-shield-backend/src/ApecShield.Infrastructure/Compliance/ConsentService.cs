using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Compliance;
using ApecShield.Application.Features.Settings;
using ApecShield.Domain.Compliance;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace ApecShield.Infrastructure.Compliance;

/// <inheritdoc cref="IConsentService"/>
internal sealed class ConsentService(
    ApecShieldDbContext db,
    ISystemSettings settings,
    IMemoryCache cache,
    IAuditLogger audit,
    TimeProvider time) : IConsentService
{
    private static readonly TimeSpan CacheFor = TimeSpan.FromMinutes(5);

    public async Task<ConsentStatusDto> StatusAsync(Guid userId, CancellationToken cancellationToken)
    {
        var current = await CurrentVersionAsync(cancellationToken);
        var latest = await db.ConsentRecords.AsNoTracking().Where(c => c.UserId == userId)
            .OrderByDescending(c => c.AcceptedAt).Select(c => new { c.PolicyVersion, c.AcceptedAt }).FirstOrDefaultAsync(cancellationToken);
        var accepted = current > 0 && await db.ConsentRecords.AnyAsync(c => c.UserId == userId && c.PolicyVersion == current, cancellationToken);
        return new ConsentStatusDto(current, latest?.PolicyVersion, latest?.AcceptedAt, current > 0 && !accepted);
    }

    public async Task<bool> IsRequiredAsync(Guid userId, CancellationToken cancellationToken)
    {
        var current = await CurrentVersionAsync(cancellationToken);
        if (current == 0)
        {
            return false;
        }

        return await cache.GetOrCreateAsync(Key(userId, current), async entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = CacheFor;
            return !await db.ConsentRecords.AnyAsync(c => c.UserId == userId && c.PolicyVersion == current, cancellationToken);
        });
    }

    public async Task<Result<ConsentStatusDto>> AcceptAsync(Guid userId, AcceptConsentRequest request, string? ipHash,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var current = await CurrentVersionAsync(cancellationToken);
        if (current == 0)
        {
            return Error.Conflict(ComplianceErrors.NoPolicy);
        }

        if (request.Version != current)
        {
            return Error.Conflict(ComplianceErrors.ConsentVersionMismatch);
        }

        if (!await db.ConsentRecords.AnyAsync(c => c.UserId == userId && c.PolicyVersion == current, cancellationToken))
        {
            var record = ConsentRecord.Create(userId, current, request.Language, ipHash, time.GetUtcNow());
            db.ConsentRecords.Add(record);
            audit.Add(AuditActions.ConsentAccepted, "Consent", record.Id.ToString(), new { version = current, request.Language }, userId);
            await db.SaveChangesAsync(cancellationToken);
        }

        cache.Set(Key(userId, current), false, CacheFor);
        return await StatusAsync(userId, cancellationToken);
    }

    private async Task<int> CurrentVersionAsync(CancellationToken cancellationToken) =>
        await settings.GetIntAsync(SettingKeys.PrivacyPolicyVersion, cancellationToken) ?? 0;

    private static string Key(Guid userId, int version) => $"apec:consent:{userId:N}:{version}";
}
