using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Interop;

/// <summary>
/// Import and export of bank questions. Import is two calls with the same file: a preview report, then the
/// confirmed import into a category (all items in one transaction). Files are parsed with external entities
/// and DTDs disabled, archives with size and entry limits; embedded images go through the image pipeline.
/// </summary>
public interface IQuestionInteropService
{
    Task<Result<ImportPreviewDto>> PreviewAsync(QuestionFormat format, Stream content, long length, CancellationToken cancellationToken);

    /// <summary>
    /// Imports into <paramref name="categoryId"/> (owned or shared as Editor). With <paramref name="createSubcategories"/>,
    /// categories named in the file become subcategories of it.
    /// </summary>
    Task<Result<ImportResultDto>> ImportAsync(QuestionFormat format, Stream content, long length, Guid categoryId,
        bool createSubcategories, CancellationToken cancellationToken);

    Task<Result<ExportFileDto>> ExportAsync(Guid categoryId, bool includeSubcategories, QuestionFormat format,
        CancellationToken cancellationToken);
}
