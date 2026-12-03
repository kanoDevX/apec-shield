using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Admin.BulkImport;

/// <summary>Bulk creation of student accounts from CSV/XLSX with one-time credential slips.</summary>
public interface IBulkStudentImportService
{
    Task<Result<BulkImportPreviewDto>> PreviewAsync(Stream file, string fileName, CancellationToken cancellationToken);

    Task<Result<BulkImportResultDto>> ConfirmAsync(Guid importId, string slipLanguage, CancellationToken cancellationToken);

    /// <summary>Returns the slip and deletes it; a second call fails with NotFound.</summary>
    Result<CredentialSlip> TakeSlip(Guid slipToken);
}
