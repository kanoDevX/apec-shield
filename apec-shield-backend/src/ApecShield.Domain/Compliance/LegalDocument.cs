using ApecShield.Domain.Common;

namespace ApecShield.Domain.Compliance;

/// <summary>
/// The text of a legal document (privacy notice) in one language and version, written by the Admin. Users consent to
/// the version named by the <c>Privacy.PolicyVersion</c> setting.
/// </summary>
public sealed class LegalDocument : Entity
{
    private LegalDocument()
    {
        Language = string.Empty;
        Title = string.Empty;
        Body = string.Empty;
    }

    public LegalDocumentKind Kind { get; private set; }

    public int Version { get; private set; }

    public string Language { get; private set; }

    public string Title { get; private set; }

    /// <summary>Sanitised rich text.</summary>
    public string Body { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    public Guid UpdatedBy { get; private set; }

    public static LegalDocument Create(LegalDocumentKind kind, int version, string language, string title, string body, Guid by,
        DateTimeOffset now)
    {
        Guard.That(version > 0, "LEGAL_VERSION_INVALID");
        var document = new LegalDocument
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            Version = version,
            Language = Guard.NotBlank(language, "LEGAL_LANGUAGE_INVALID", 5),
        };
        document.Update(title, body, by, now);
        return document;
    }

    public void Update(string title, string body, Guid by, DateTimeOffset now)
    {
        Title = Guard.NotBlank(title, "LEGAL_TITLE_INVALID", DomainLimits.LegalTitle);
        Body = Guard.NotBlank(body, "LEGAL_BODY_INVALID", DomainLimits.LegalBody);
        UpdatedBy = by;
        UpdatedAt = now;
    }
}
