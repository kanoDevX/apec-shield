using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Domain.Security;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using ApecShield.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Identity.Tokens;

/// <summary>
/// Refresh tokens: random 256-bit values stored as SHA-256 hashes. Every refresh rotates the token
/// within its family; presenting an already rotated (revoked) token is treated as theft and revokes
/// the whole family.
/// </summary>
public sealed class RefreshTokenService(ApecShieldDbContext db, IOptions<AuthOptions> options, TimeProvider time, IAuditLogger audit)
{
    public sealed record Issued(string Token, DateTimeOffset ExpiresAt);

    public enum RotationStatus
    {
        Rotated,
        Invalid,
        Reused,
    }

    public sealed record Rotation(RotationStatus Status, Guid? UserId = null, Issued? Next = null);

    /// <summary>Starts a new family (login). Saved together with the caller's unit of work.</summary>
    public Issued StartFamily(AppUser user, string role, string? ipHash)
    {
        ArgumentNullException.ThrowIfNull(user);
        var now = time.GetUtcNow();
        return Add(user.Id, Guid.NewGuid(), now, Lifetime(role, now, now), ipHash).Issued;
    }

    /// <summary>
    /// Validates and rotates a presented token and saves. <paramref name="roleOfValidUser"/> returns the
    /// user's role, or <c>null</c> when the user may no longer refresh.
    /// </summary>
    public async Task<Rotation> RotateAsync(string? presented, Func<Guid, Task<string?>> roleOfValidUser,
        string? ipHash, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(roleOfValidUser);
        if (string.IsNullOrWhiteSpace(presented) || presented.Length > 128)
        {
            return new Rotation(RotationStatus.Invalid);
        }

        var hash = TokenHashing.Sha256Hex(presented);
        var current = await db.RefreshTokens.SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);
        if (current is null)
        {
            return new Rotation(RotationStatus.Invalid);
        }

        var now = time.GetUtcNow();
        if (current.RevokedAt is not null)
        {
            return await ReuseDetectedAsync(current, cancellationToken);
        }

        var role = current.IsActive(now) ? await roleOfValidUser(current.UserId) : null;
        if (role is null)
        {
            await RevokeFamilyAsync(current.FamilyId, cancellationToken);
            return new Rotation(RotationStatus.Invalid, current.UserId);
        }

        // Atomic claim: of two concurrent refreshes with the same token only one wins; the other is reuse.
        var claimed = await db.RefreshTokens.Where(t => t.Id == current.Id && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
        if (claimed == 0)
        {
            return await ReuseDetectedAsync(current, cancellationToken);
        }

        var familyStart = await db.RefreshTokens.Where(t => t.FamilyId == current.FamilyId)
            .MinAsync(t => t.CreatedAt, cancellationToken);
        var (next, entity) = Add(current.UserId, current.FamilyId, now, Lifetime(role, now, familyStart), ipHash);
        await db.SaveChangesAsync(cancellationToken);
        await db.RefreshTokens.Where(t => t.Id == current.Id)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.ReplacedById, entity.Id), cancellationToken);
        return new Rotation(RotationStatus.Rotated, current.UserId, next);
    }

    private async Task<Rotation> ReuseDetectedAsync(RefreshToken token, CancellationToken cancellationToken)
    {
        await RevokeFamilyAsync(token.FamilyId, cancellationToken);
        await audit.WriteAsync(AuditActions.RefreshTokenReuse, "RefreshTokenFamily", token.FamilyId.ToString(),
            actorId: token.UserId, cancellationToken: cancellationToken);
        return new Rotation(RotationStatus.Reused, token.UserId);
    }

    public async Task RevokeByTokenAsync(string? presented, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(presented) || presented.Length > 128)
        {
            return;
        }

        var hash = TokenHashing.Sha256Hex(presented);
        var familyId = await db.RefreshTokens.Where(t => t.TokenHash == hash).Select(t => (Guid?)t.FamilyId)
            .SingleOrDefaultAsync(cancellationToken);
        if (familyId is { } id)
        {
            await RevokeFamilyAsync(id, cancellationToken);
        }
    }

    /// <summary>Ends every session of a user (password change/reset, deactivation, MFA reset).</summary>
    public Task<int> RevokeAllForUserAsync(Guid userId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }

    private Task<int> RevokeFamilyAsync(Guid familyId, CancellationToken cancellationToken)
    {
        var now = time.GetUtcNow();
        return db.RefreshTokens.Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), cancellationToken);
    }

    private (Issued Issued, RefreshToken Entity) Add(Guid userId, Guid familyId, DateTimeOffset now, TimeSpan lifetime,
        string? ipHash)
    {
        var token = TokenHashing.NewToken();
        var entity = RefreshToken.Issue(userId, TokenHashing.Sha256Hex(token), familyId, now, lifetime, ipHash);
        db.RefreshTokens.Add(entity); // the sequential GUID key is generated here, before saving
        return (new Issued(token, entity.ExpiresAt), entity);
    }

    /// <summary>Sliding lifetime (12 h students, 7 days staff), never beyond the family's absolute limit.</summary>
    private TimeSpan Lifetime(string role, DateTimeOffset now, DateTimeOffset familyStart)
    {
        var settings = options.Value;
        var sliding = string.Equals(role, Roles.Student, StringComparison.Ordinal)
            ? TimeSpan.FromHours(settings.StudentRefreshHours)
            : TimeSpan.FromDays(settings.StaffRefreshDays);
        var absoluteEnd = familyStart.AddDays(settings.AbsoluteRefreshDays);
        var lifetime = now + sliding > absoluteEnd ? absoluteEnd - now : sliding;
        return lifetime > TimeSpan.Zero ? lifetime : TimeSpan.FromSeconds(1);
    }
}
