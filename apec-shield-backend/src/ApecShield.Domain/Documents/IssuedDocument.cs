using System.Globalization;
using ApecShield.Domain.Common;

namespace ApecShield.Domain.Documents;

/// <summary>
/// A generated official document (F12). The PDF is kept for <see cref="RetentionDays"/> days; the record with its
/// SHA-256 stays so the QR code keeps verifying. The id is random (not sequential): it is the verification token.
/// </summary>
public sealed class IssuedDocument : Entity
{
    public const int RetentionDays = 30;

    private IssuedDocument()
    {
        Number = string.Empty;
        Sha256 = string.Empty;
        Language = string.Empty;
    }

    public DocumentKind Kind { get; private set; }

    /// <summary>Human-readable number printed on the document, e.g. <c>ERS-20261205-3F9A1C2B</c>.</summary>
    public string Number { get; private set; }

    public Guid ModuleId { get; private set; }

    public Guid? TestId { get; private set; }

    public Guid? StudentId { get; private set; }

    public Guid? AttemptId { get; private set; }

    public string Language { get; private set; }

    /// <summary>Lower-case hex SHA-256 of <see cref="Content"/>.</summary>
    public string Sha256 { get; private set; }

    /// <summary>The PDF; removed by retention after <see cref="ExpiresAt"/>.</summary>
    public byte[]? Content { get; private set; }

    public Guid IssuedBy { get; private set; }

    public DateTimeOffset IssuedAt { get; private set; }

    public DateTimeOffset ExpiresAt { get; private set; }

    public static IssuedDocument Reserve(DocumentKind kind, DocumentSubject subject, string language, Guid issuedBy, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(subject);
        Guard.That(Enum.IsDefined(kind), "DOCUMENT_KIND_INVALID");
        var id = Guid.NewGuid();
        var prefix = kind switch
        {
            DocumentKind.ExamRecordSheet => "ERS",
            DocumentKind.StudentResultSheet => "SRS",
            _ => "VIR",
        };
        return new IssuedDocument
        {
            Id = id,
            Kind = kind,
            Number = string.Create(CultureInfo.InvariantCulture,
                $"{prefix}-{now:yyyyMMdd}-{id.ToString("N")[..8].ToUpperInvariant()}"),
            ModuleId = Guard.NotEmpty(subject.ModuleId, "DOCUMENT_MODULE_REQUIRED"),
            TestId = subject.TestId,
            StudentId = subject.StudentId,
            AttemptId = subject.AttemptId,
            Language = Guard.NotBlank(language, "DOCUMENT_LANGUAGE_INVALID", 5),
            IssuedBy = Guard.NotEmpty(issuedBy, "DOCUMENT_ISSUER_REQUIRED"),
            IssuedAt = now,
            ExpiresAt = now.AddDays(RetentionDays),
        };
    }

    public void Attach(byte[] content, string sha256Hex)
    {
        ArgumentNullException.ThrowIfNull(content);
        Guard.That(content.Length > 0, "DOCUMENT_EMPTY");
        Guard.That(sha256Hex is { Length: DomainLimits.HashHex }, "DOCUMENT_HASH_INVALID");
        Content = content;
        Sha256 = sha256Hex;
    }

    public void Expire() => Content = null;
}
