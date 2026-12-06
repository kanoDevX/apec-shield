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
        var documents = new List<ConsentDocumentStatusDto>(LegalKinds.RequireAcceptance.Count);
        foreach (var kind in LegalKinds.RequireAcceptance)
        {
            var current = await CurrentVersionAsync(kind, cancellationToken);
            var latest = await db.ConsentRecords.AsNoTracking().Where(c => c.UserId == userId && c.Kind == kind)
                .OrderByDescending(c => c.AcceptedAt).Select(c => new { c.PolicyVersion, c.AcceptedAt }).FirstOrDefaultAsync(cancellationToken);
            var accepted = current > 0
                && await db.ConsentRecords.AnyAsync(c => c.UserId == userId && c.Kind == kind && c.PolicyVersion == current, cancellationToken);
            documents.Add(new ConsentDocumentStatusDto(kind, current, latest?.PolicyVersion, latest?.AcceptedAt, current > 0 && !accepted));
        }

        var privacy = documents[0];
        return new ConsentStatusDto(privacy.CurrentVersion, privacy.AcceptedVersion, privacy.AcceptedAt, documents.Exists(d => d.Required),
            documents);
    }

    public async Task<bool> IsRequiredAsync(Guid userId, CancellationToken cancellationToken)
    {
        foreach (var kind in LegalKinds.RequireAcceptance)
        {
            var current = await CurrentVersionAsync(kind, cancellationToken);
            if (current == 0)
            {
                continue;
            }

            var required = await cache.GetOrCreateAsync(Key(userId, kind, current), async entry =>
            {
                entry.AbsoluteExpirationRelativeToNow = CacheFor;
                return !await db.ConsentRecords.AnyAsync(c => c.UserId == userId && c.Kind == kind && c.PolicyVersion == current,
                    cancellationToken);
            });
            if (required)
            {
                return true;
            }
        }

        return false;
    }

    public async Task<Result<ConsentStatusDto>> AcceptAsync(Guid userId, AcceptConsentRequest request, string? ipHash,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var kind = request.Kind;
        var current = await CurrentVersionAsync(kind, cancellationToken);
        if (current == 0)
        {
            return Error.Conflict(ComplianceErrors.NoPolicy);
        }

        if (request.Version != current)
        {
            return Error.Conflict(ComplianceErrors.ConsentVersionMismatch);
        }

        if (!await db.ConsentRecords.AnyAsync(c => c.UserId == userId && c.Kind == kind && c.PolicyVersion == current, cancellationToken))
        {
            var record = ConsentRecord.Create(userId, current, request.Language, ipHash, time.GetUtcNow(), kind);
            db.ConsentRecords.Add(record);
            audit.Add(AuditActions.ConsentAccepted, "Consent", record.Id.ToString(),
                new { kind = kind.ToString(), version = current, request.Language }, userId);
            await db.SaveChangesAsync(cancellationToken);
        }

        cache.Set(Key(userId, kind, current), false, CacheFor);
        return await StatusAsync(userId, cancellationToken);
    }

    private async Task<int> CurrentVersionAsync(LegalDocumentKind kind, CancellationToken cancellationToken) =>
        await settings.GetIntAsync(LegalKinds.VersionSetting(kind), cancellationToken) ?? 0;

    private static string Key(Guid userId, LegalDocumentKind kind, int version) => $"apec:consent:{userId:N}:{kind}:{version}";
}
