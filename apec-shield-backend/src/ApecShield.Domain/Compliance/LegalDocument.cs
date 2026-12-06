using ApecShield.Domain.Common;

namespace ApecShield.Domain.Compliance;

/// <summary>
/// One language of one version of a legal text, written in Markdown by the Admin (or seeded from a draft template). A
/// version is put in force by publishing it; once published or accepted by anybody it is frozen and edits go into a new
/// version. The text may contain placeholders such as <c>{{College.LegalName}}</c>, filled from the settings when shown.
/// </summary>
public sealed class LegalDocument : Entity
{
    private LegalDocument()
    {
        Language = string.Empty;
        Title = string.Empty;
        BodyMarkdown = string.Empty;
    }

    public LegalDocumentKind Kind { get; private set; }

    public int Version { get; private set; }

    public string Language { get; private set; }

    public string Title { get; private set; }

    public string BodyMarkdown { get; private set; }

    /// <summary>Seeded draft that nobody has edited yet: the college's lawyer still has to review it.</summary>
    public bool IsTemplate { get; private set; }

    public DateTimeOffset UpdatedAt { get; private set; }

    /// <summary>The Admin who last edited the text; <see langword="null"/> for a seeded template.</summary>
    public Guid? UpdatedBy { get; private set; }

    public DateTimeOffset? PublishedAt { get; private set; }

    public Guid? PublishedBy { get; private set; }

    public bool IsPublished => PublishedAt is not null;

    public static LegalDocument Create(LegalDocumentKind kind, int version, string language, string title, string bodyMarkdown, Guid? by,
        DateTimeOffset now, bool isTemplate = false)
    {
        Guard.That(Enum.IsDefined(kind), "LEGAL_KIND_INVALID");
        Guard.That(version > 0, "LEGAL_VERSION_INVALID");
        var document = new LegalDocument
        {
            Id = Guid.NewGuid(),
            Kind = kind,
            Version = version,
            Language = Guard.NotBlank(language, "LEGAL_LANGUAGE_INVALID", 5),
        };
        document.Update(title, bodyMarkdown, by, now);
        document.IsTemplate = isTemplate;
        return document;
    }

    public void Update(string title, string bodyMarkdown, Guid? by, DateTimeOffset now)
    {
        Guard.That(!IsPublished, "LEGAL_VERSION_IN_USE");
        Title = Guard.NotBlank(title, "LEGAL_TITLE_INVALID", DomainLimits.LegalTitle);
        BodyMarkdown = Guard.NotBlank(bodyMarkdown, "LEGAL_BODY_INVALID", DomainLimits.LegalBody);
        IsTemplate = false;
        UpdatedBy = by;
        UpdatedAt = now;
    }

    /// <summary>Idempotent: the first publication is the one that counts.</summary>
    public void MarkPublished(Guid? by, DateTimeOffset now)
    {
        if (PublishedAt is null)
        {
            PublishedAt = now;
            PublishedBy = by;
        }
    }
}
