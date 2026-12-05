using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Files;

namespace ApecShield.Application.Features.Documents;

/// <summary>
/// Official PDF documents (F12) in en/ru/kk. Each is generated on demand, stored for 30 days with its SHA-256 and
/// carries a QR code to <c>GET /api/v1/documents/verify/{docId}</c>.
/// </summary>
public interface IDocumentService
{
    Task<Result<FileDownload>> ExamRecordSheetAsync(Guid testId, string language, CancellationToken cancellationToken);

    /// <summary>One student's results: one test (<paramref name="testId"/>) or the whole module.</summary>
    Task<Result<FileDownload>> StudentResultSheetAsync(Guid moduleId, Guid studentId, Guid? testId, string language,
        CancellationToken cancellationToken);

    Task<Result<FileDownload>> IncidentReportAsync(Guid attemptId, string language, CancellationToken cancellationToken);

    /// <summary>A stored document again (within 30 days).</summary>
    Task<Result<FileDownload>> DownloadAsync(Guid documentId, CancellationToken cancellationToken);

    Task<DocumentVerificationDto> VerifyAsync(Guid documentId, CancellationToken cancellationToken);
}
