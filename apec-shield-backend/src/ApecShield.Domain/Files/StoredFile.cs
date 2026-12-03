using ApecShield.Domain.Common;

namespace ApecShield.Domain.Files;

/// <summary>Metadata of an uploaded file. The bytes live outside the web root under <see cref="StoredName"/>.</summary>
public sealed class StoredFile : Entity
{
    private StoredFile()
    {
        OriginalFileName = string.Empty;
        StoredName = string.Empty;
        DetectedContentType = string.Empty;
        Sha256 = string.Empty;
    }

    public Guid OwnerId { get; private set; }

    public FilePurpose Purpose { get; private set; }

    /// <summary>Sanitized display name; never used to build a path.</summary>
    public string OriginalFileName { get; private set; }

    /// <summary>Random server-generated name.</summary>
    public string StoredName { get; private set; }

    /// <summary>Content type detected from magic bytes, not taken from the client.</summary>
    public string DetectedContentType { get; private set; }

    public long SizeBytes { get; private set; }

    public string Sha256 { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    public static StoredFile Create(Guid ownerId, FilePurpose purpose, string originalFileName, string storedName,
        string detectedContentType, long sizeBytes, string sha256, DateTimeOffset now)
    {
        Guard.That(sizeBytes > 0, "FILE_EMPTY");
        return new StoredFile
        {
            OwnerId = Guard.NotEmpty(ownerId, "FILE_OWNER_REQUIRED"),
            Purpose = purpose,
            OriginalFileName = Guard.NotBlank(originalFileName, "FILE_NAME_INVALID", DomainLimits.FileName),
            StoredName = Guard.NotBlank(storedName, "FILE_STORED_NAME_INVALID", 100),
            DetectedContentType = Guard.NotBlank(detectedContentType, "FILE_CONTENT_TYPE_INVALID", DomainLimits.ContentType),
            SizeBytes = sizeBytes,
            Sha256 = Guard.NotBlank(sha256, "FILE_HASH_INVALID", DomainLimits.HashHex),
            CreatedAt = now,
        };
    }
}
