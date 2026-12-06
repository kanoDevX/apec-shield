using ApecShield.Domain.Common;

namespace ApecShield.Domain.Security;

/// <summary>
/// Hashed refresh token. Tokens of one login form a family; reusing a rotated token revokes the
/// whole family (reuse detection).
/// </summary>
public sealed class RefreshToken : Entity
{
    private RefreshToken()
    {
        TokenHash = string.Empty;
    }

    public Guid UserId { get; private set; }

    public string TokenHash { get; private set; }

    public Guid FamilyId { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    [PersonalData(Purpose = "Session security: keyed hash of the client address", Retention = "30 days after the session expires")]
    public string? CreatedIpHash { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public Guid? ReplacedById { get; private set; }

    public static RefreshToken Issue(Guid userId, string tokenHash, Guid familyId, DateTimeOffset now, TimeSpan lifetime,
        string? ipHash)
    {
        Guard.That(lifetime > TimeSpan.Zero, "REFRESH_LIFETIME_INVALID");
        return new RefreshToken
        {
            UserId = Guard.NotEmpty(userId, "USER_ID_REQUIRED"),
            TokenHash = Guard.NotBlank(tokenHash, "REFRESH_HASH_INVALID", DomainLimits.HashHex),
            FamilyId = Guard.NotEmpty(familyId, "REFRESH_FAMILY_REQUIRED"),
            CreatedAt = now,
            ExpiresAt = now + lifetime,
            CreatedIpHash = Guard.Optional(ipHash, "REFRESH_IP_HASH_INVALID", DomainLimits.HashHex),
        };
    }

    public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;

    public void Revoke(DateTimeOffset now, Guid? replacedById = null)
    {
        RevokedAt ??= now;
        ReplacedById ??= replacedById;
    }
}
