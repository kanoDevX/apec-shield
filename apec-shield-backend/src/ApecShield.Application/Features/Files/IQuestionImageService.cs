using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Files;

/// <summary>
/// Question images: validated by extension and magic bytes, decoded and re-encoded (metadata
/// stripped), stored outside the web root, served only to the owner or to students whose attempt
/// contains the question. No URL-based import exists (SSRF).
/// </summary>
public interface IQuestionImageService
{
    Task<Result<StoredFileDto>> UploadAsync(Stream content, string fileName, long length, CancellationToken cancellationToken);

    Task<Result<FileDownload>> OpenAsync(Guid fileId, CancellationToken cancellationToken);
}
