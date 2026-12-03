using System.Security.Cryptography;
using ApecShield.Application.Common.Abstractions;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Files;
using ApecShield.Domain.Common;
using ApecShield.Domain.Files;
using ApecShield.Infrastructure.Options;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace ApecShield.Infrastructure.Files;

internal sealed class QuestionImageService(
    ApecShieldDbContext db,
    IFileStorage storage,
    ICurrentUser currentUser,
    IOptions<FileStorageOptions> options,
    TimeProvider time,
    IAuditLogger audit) : IQuestionImageService
{
    public const string TypeNotAllowedCode = "FILE_TYPE_NOT_ALLOWED";
    public const string NotFoundCode = "FILE_NOT_FOUND";
    private const int HeaderBytes = 16;
    private const long Megabyte = 1024 * 1024;

    public async Task<Result<StoredFileDto>> UploadAsync(Stream content, string fileName, long length, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(content);
        var ownerId = currentUser.UserId ?? throw new InvalidOperationException("Upload requires a user.");
        var maxBytes = options.Value.MaxImageMegabytes * Megabyte;
        if (length <= 0)
        {
            return Error.Validation("FILE_EMPTY");
        }

        if (length > maxBytes)
        {
            return Error.Validation("FILE_TOO_LARGE", detail: $"At most {options.Value.MaxImageMegabytes} MB.");
        }

        var bytes = await ReadBoundedAsync(content, maxBytes, cancellationToken);
        if (bytes is null)
        {
            return Error.Validation("FILE_TOO_LARGE");
        }

        var format = FileSignatures.DetectImage(bytes.AsSpan(0, Math.Min(HeaderBytes, bytes.Length)));
        if (format is not { } detected || !FileSignatures.ExtensionMatches(detected, Path.GetExtension(fileName ?? string.Empty)))
        {
            return Error.Validation(TypeNotAllowedCode, detail: "Only PNG, JPEG and WEBP images are allowed.");
        }

        var image = ImageReencoder.Reencode(bytes, detected);
        if (!image.IsSuccess)
        {
            return image.Error;
        }

        var used = await db.StoredFiles.Where(f => f.OwnerId == ownerId).SumAsync(f => (long?)f.SizeBytes, cancellationToken) ?? 0;
        if (used + image.Value.Content.Length > options.Value.TeacherQuotaMegabytes * Megabyte)
        {
            return Error.Conflict("STORAGE_QUOTA_EXCEEDED");
        }

        var storedName = await storage.SaveAsync(image.Value.Content, FileSignatures.Extension(detected), cancellationToken);
        var file = StoredFile.Create(ownerId, FilePurpose.QuestionImage, DisplayName(fileName), storedName,
            FileSignatures.ContentType(detected), image.Value.Content.Length,
            Convert.ToHexStringLower(SHA256.HashData(image.Value.Content)), time.GetUtcNow());
        db.StoredFiles.Add(file);
        audit.Add(AuditActions.FileUploaded, "StoredFile", file.Id.ToString(), new { file.SizeBytes, file.DetectedContentType });

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch
        {
            await storage.DeleteAsync(storedName, CancellationToken.None); // no orphaned blobs
            throw;
        }

        return new StoredFileDto(file.Id, file.DetectedContentType, file.SizeBytes, image.Value.Width, image.Value.Height);
    }

    public async Task<Result<FileDownload>> OpenAsync(Guid fileId, CancellationToken cancellationToken)
    {
        var file = await db.StoredFiles.SingleOrDefaultAsync(
            f => f.Id == fileId && f.Purpose == FilePurpose.QuestionImage, cancellationToken);
        if (file is null || !await MayReadAsync(file, cancellationToken))
        {
            return Error.NotFound(NotFoundCode);
        }

        var extension = Path.GetExtension(file.StoredName);
        return new FileDownload(storage.OpenRead(file.StoredName), file.DetectedContentType, $"image{extension}");
    }

    /// <summary>The owner, or a student whose attempt contains a question using the image.</summary>
    private async Task<bool> MayReadAsync(StoredFile file, CancellationToken cancellationToken)
    {
        var userId = currentUser.UserId;
        if (userId == file.OwnerId)
        {
            return true;
        }

        if (!string.Equals(currentUser.Role, Roles.Student, StringComparison.Ordinal))
        {
            return false;
        }

        // Row-level security limits Attempts (and their questions) to the student's own rows.
        return await (from aq in db.AttemptQuestions
                      join q in db.Questions on aq.QuestionId equals q.Id
                      join a in db.Attempts on aq.AttemptId equals a.Id
                      where a.StudentId == userId && q.ImageFileId == file.Id
                      select aq.AttemptId).AnyAsync(cancellationToken);
    }

    private static async Task<byte[]?> ReadBoundedAsync(Stream content, long maxBytes, CancellationToken cancellationToken)
    {
        using var buffer = new MemoryStream();
        var chunk = new byte[81920];
        int read;
        while ((read = await content.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }

    /// <summary>The client's file name is kept for display only: no path, no control or reserved characters.</summary>
    private static string DisplayName(string? fileName)
    {
        var name = Path.GetFileName(fileName ?? string.Empty);
        var invalid = Path.GetInvalidFileNameChars();
        var cleaned = new string(name.Where(c => !char.IsControl(c) && Array.IndexOf(invalid, c) < 0).ToArray()).Trim();
        if (cleaned.Length == 0)
        {
            cleaned = "image";
        }

        return cleaned.Length <= DomainLimits.FileName ? cleaned : cleaned[..DomainLimits.FileName];
    }
}
