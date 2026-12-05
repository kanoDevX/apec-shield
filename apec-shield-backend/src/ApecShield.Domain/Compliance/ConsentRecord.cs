using ApecShield.Domain.Common;

namespace ApecShield.Domain.Compliance;

/// <summary>Proof that a user accepted a version of the privacy notice (F19). Append-only.</summary>
public sealed class ConsentRecord : Entity
{
    private ConsentRecord()
    {
        Language = string.Empty;
    }

    public Guid UserId { get; private set; }

    public int PolicyVersion { get; private set; }

    public string Language { get; private set; }

    public DateTimeOffset AcceptedAt { get; private set; }

    /// <summary>Keyed hash of the client address (never the address itself).</summary>
    public string? IpHash { get; private set; }

    public static ConsentRecord Create(Guid userId, int policyVersion, string language, string? ipHash, DateTimeOffset now)
    {
        Guard.That(policyVersion > 0, "CONSENT_VERSION_INVALID");
        return new ConsentRecord
        {
            Id = Guid.NewGuid(),
            UserId = Guard.NotEmpty(userId, "CONSENT_USER_REQUIRED"),
            PolicyVersion = policyVersion,
            Language = Guard.NotBlank(language, "CONSENT_LANGUAGE_INVALID", 5),
            IpHash = Guard.Optional(ipHash, "CONSENT_IP_HASH_INVALID", DomainLimits.HashHex),
            AcceptedAt = now,
        };
    }
}
