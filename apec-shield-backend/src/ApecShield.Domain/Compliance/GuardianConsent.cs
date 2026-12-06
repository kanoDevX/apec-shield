using ApecShield.Domain.Common;

namespace ApecShield.Domain.Compliance;

/// <summary>
/// Confirms that the college holds the signed consent of a parent or legal representative of a student under 18 (spec
/// §14 #17). The paper form stays at the college office: only its number is stored. Without a consent on file a minor
/// cannot sign in. One row per student; revoking keeps the row with the reason.
/// </summary>
public sealed class GuardianConsent : Entity
{
    private GuardianConsent()
    {
    }

    public Guid StudentId { get; private set; }

    public bool ConsentOnFile { get; private set; }

    /// <summary>Number of the paper form at the college office.</summary>
    [PersonalData(Purpose = "Find the signed guardian consent form", Retention = "while the account exists")]
    public string? DocumentRef { get; private set; }

    public Guid RecordedBy { get; private set; }

    public DateTimeOffset RecordedAt { get; private set; }

    public DateTimeOffset? RevokedAt { get; private set; }

    public string? RevokeReason { get; private set; }

    public static GuardianConsent Record(Guid studentId, string documentRef, Guid by, DateTimeOffset now)
    {
        var consent = new GuardianConsent
        {
            Id = Guid.NewGuid(),
            StudentId = Guard.NotEmpty(studentId, "GUARDIAN_CONSENT_STUDENT_REQUIRED"),
        };
        consent.Renew(documentRef, by, now);
        return consent;
    }

    public void Renew(string documentRef, Guid by, DateTimeOffset now)
    {
        DocumentRef = Guard.NotBlank(documentRef, "GUARDIAN_CONSENT_DOCUMENT_REQUIRED", DomainLimits.GuardianDocumentRef);
        ConsentOnFile = true;
        RecordedBy = by;
        RecordedAt = now;
        RevokedAt = null;
        RevokeReason = null;
    }

    public void Revoke(string reason, Guid by, DateTimeOffset now)
    {
        Guard.That(ConsentOnFile, "GUARDIAN_CONSENT_NOT_ON_FILE");
        RevokeReason = Guard.NotBlank(reason, "GUARDIAN_CONSENT_REASON_REQUIRED", DomainLimits.DataRequestNote);
        ConsentOnFile = false;
        RecordedBy = by;
        RevokedAt = now;
    }
}
