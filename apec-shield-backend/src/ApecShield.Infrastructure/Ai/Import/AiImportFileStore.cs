using System.Security.Cryptography;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Files;
using ApecShield.Infrastructure.Files;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Ai.Import;

/// <summary>
/// Verifies an AI import upload (size, extension, content) and stores it outside the web root under a generated name.
/// The metadata row is added to the unit of work; the caller saves it (and calls <see cref="DiscardAsync"/> on failure).
/// </summary>
internal sealed class AiImportFileStore(
    ApecShieldDbContext db,
    IFileStorage storage,
    IOptions<FileStorageOptions> options,
    TimeProvider time)
{
    private const long Megabyte = 1024 * 1024;

    public async Task<Result<StoredFile>> SaveAsync(Guid ownerId, AiUpload upload, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(upload);
        var maxBytes = options.Value.MaxAiImportMegabytes * Megabyte;
        if (upload.Length <= 0)
        {
            return Error.Validation("FILE_EMPTY");
        }

        if (upload.Length > maxBytes)
        {
            return Error.Validation("FILE_TOO_LARGE", detail: $"At most {options.Value.MaxAiImportMegabytes} MB.");
        }

        var bytes = await FileNames.ReadBoundedAsync(upload.Content, maxBytes, cancellationToken);
        if (bytes is null || bytes.Length == 0)
        {
            return Error.Validation(bytes is null ? "FILE_TOO_LARGE" : "FILE_EMPTY");
        }

        var inspected = AiImportFileInspector.Inspect(bytes, upload.FileName);
        if (!inspected.IsSuccess)
        {
            return inspected.Error;
        }

        var used = await db.StoredFiles.Where(f => f.OwnerId == ownerId).SumAsync(f => (long?)f.SizeBytes, cancellationToken) ?? 0;
        if (used + bytes.Length > options.Value.TeacherQuotaMegabytes * Megabyte)
        {
            return Error.Conflict("STORAGE_QUOTA_EXCEEDED");
        }

        var storedName = await storage.SaveAsync(bytes, inspected.Value.Extension, cancellationToken);
        var file = StoredFile.Create(ownerId, FilePurpose.AiImport, FileNames.Display(upload.FileName, "document" + inspected.Value.Extension),
            storedName, inspected.Value.ContentType, bytes.Length, Convert.ToHexStringLower(SHA256.HashData(bytes)), time.GetUtcNow());
        db.StoredFiles.Add(file);
        return file;
    }

    /// <summary>Removes the blob of a file whose row was not saved (no orphaned blobs).</summary>
    public Task DiscardAsync(StoredFile file) => storage.DeleteAsync(file.StoredName, CancellationToken.None);
}
