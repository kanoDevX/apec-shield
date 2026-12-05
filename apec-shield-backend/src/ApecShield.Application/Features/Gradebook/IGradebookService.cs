using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Files;

namespace ApecShield.Application.Features.Gradebook;

/// <summary>The module gradebook (F11).</summary>
public interface IGradebookService
{
    Task<Result<GradebookDto>> GetAsync(Guid moduleId, CancellationToken cancellationToken);

    Task<Result<GradebookDto>> SaveItemsAsync(Guid moduleId, SaveGradebookItemsRequest request, CancellationToken cancellationToken);

    Task<Result<GradebookRowDto>> AdjustAsync(Guid moduleId, Guid studentId, AdjustGradeRequest request, CancellationToken cancellationToken);

    /// <summary>Publishes (or withdraws) the grades of one item; publishing notifies the module's students.</summary>
    Task<Result<PublishResultDto>> PublishAsync(Guid moduleId, Guid testId, bool publish, CancellationToken cancellationToken);

    Task<Result<FileDownload>> ExportAsync(Guid moduleId, string language, CancellationToken cancellationToken);

    Task<StudentGradebookDto> MineAsync(Guid studentId, CancellationToken cancellationToken);
}
