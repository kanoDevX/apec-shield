using ApecShield.Domain.Common;

namespace ApecShield.Domain.Compliance;

/// <summary>
/// A data subject request (F19, spec §14 #20): made by the user or by the Admin for them, processed by the Admin. An
/// export is downloaded once through a random token whose hash is stored here; the zip is dropped after download or
/// expiry.
/// </summary>
public sealed class DataRequest : Entity
{
    public static readonly TimeSpan DownloadLifetime = TimeSpan.FromHours(24);

    private DataRequest()
    {
    }

    public Guid UserId { get; private set; }

    public DataRequestKind Kind { get; private set; }

    public DataRequestStatus Status { get; private set; }

    public Guid RequestedBy { get; private set; }

    public DateTimeOffset RequestedAt { get; private set; }

    /// <summary>By when the college should answer (stated to the user; spec §14 #20).</summary>
    public DateTimeOffset DueAt { get; private set; }

    /// <summary>Optional note written by the person making the request.</summary>
    [PersonalData(Purpose = "Explain a data subject request", Retention = "with the request")]
    public string? RequestNote { get; private set; }

    public Guid? ProcessedBy { get; private set; }

    public DateTimeOffset? ProcessedAt { get; private set; }

    /// <summary>What was kept and why (erasure), or the reason of a rejection. No personal data.</summary>
    public string? Note { get; private set; }

    public byte[]? ExportContent { get; private set; }

    public string? DownloadTokenHash { get; private set; }

    public DateTimeOffset? DownloadExpiresAt { get; private set; }

    public DateTimeOffset? DownloadedAt { get; private set; }

    public static DataRequest Create(Guid userId, DataRequestKind kind, Guid requestedBy, DateTimeOffset now, DateTimeOffset? dueAt = null,
        string? requestNote = null)
    {
        Guard.That(Enum.IsDefined(kind), "DATA_REQUEST_KIND_INVALID");
        Guard.That(dueAt is null || dueAt >= now, "DATA_REQUEST_DUE_INVALID");
        return new DataRequest
        {
            Id = Guid.NewGuid(),
            UserId = Guard.NotEmpty(userId, "DATA_REQUEST_USER_REQUIRED"),
            Kind = kind,
            Status = DataRequestStatus.Pending,
            RequestedBy = Guard.NotEmpty(requestedBy, "DATA_REQUEST_USER_REQUIRED"),
            RequestedAt = now,
            DueAt = dueAt ?? now,
            RequestNote = Guard.Optional(requestNote, "DATA_REQUEST_NOTE_TOO_LONG", DomainLimits.DataRequestNote),
        };
    }

    public void CompleteExport(byte[] zip, string tokenHash, Guid by, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(zip);
        EnsurePending(DataRequestKind.Export);
        ExportContent = zip;
        DownloadTokenHash = Guard.NotBlank(tokenHash, "DATA_REQUEST_TOKEN_INVALID", DomainLimits.HashHex);
        DownloadExpiresAt = now + DownloadLifetime;
        Finish(DataRequestStatus.Completed, null, by, now);
    }

    public void CompleteErasure(bool restricted, string? note, Guid by, DateTimeOffset now)
    {
        EnsurePending(DataRequestKind.Erase);
        Finish(restricted ? DataRequestStatus.Restricted : DataRequestStatus.Completed, note, by, now);
    }

    public void Reject(string reason, Guid by, DateTimeOffset now)
    {
        Guard.That(Status == DataRequestStatus.Pending, "DATA_REQUEST_NOT_PENDING");
        Finish(DataRequestStatus.Rejected, Guard.NotBlank(reason, "DATA_REQUEST_REASON_REQUIRED", DomainLimits.DataRequestNote), by, now);
    }

    /// <summary>Hands out the zip once: afterwards (or after expiry) the content is gone.</summary>
    public byte[]? TakeDownload(DateTimeOffset now)
    {
        if (ExportContent is null || DownloadExpiresAt is null || now >= DownloadExpiresAt)
        {
            return null;
        }

        var content = ExportContent;
        ExportContent = null;
        DownloadedAt = now;
        return content;
    }

    public void ExpireDownload() => ExportContent = null;

    private void EnsurePending(DataRequestKind kind)
    {
        Guard.That(Status == DataRequestStatus.Pending, "DATA_REQUEST_NOT_PENDING");
        Guard.That(Kind == kind, "DATA_REQUEST_KIND_MISMATCH");
    }

    private void Finish(DataRequestStatus status, string? note, Guid by, DateTimeOffset now)
    {
        Status = status;
        Note = Guard.Optional(note, "DATA_REQUEST_NOTE_TOO_LONG", DomainLimits.DataRequestNote);
        ProcessedBy = by;
        ProcessedAt = now;
    }
}
