using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Academic;

/// <summary>Academic years and semesters (F14). Changes are Admin-only; every signed-in staff member may list them.</summary>
public interface IAcademicService
{
    Task<IReadOnlyList<AcademicYearDto>> ListYearsAsync(CancellationToken cancellationToken);

    Task<IReadOnlyList<SemesterDto>> ListSemestersAsync(CancellationToken cancellationToken);

    Task<Result<AcademicYearDto>> CreateYearAsync(SaveAcademicYearRequest request, CancellationToken cancellationToken);

    Task<Result<AcademicYearDto>> UpdateYearAsync(Guid id, SaveAcademicYearRequest request, CancellationToken cancellationToken);

    Task<Result> DeleteYearAsync(Guid id, CancellationToken cancellationToken);

    Task<Result<SemesterDto>> CreateSemesterAsync(SaveSemesterRequest request, CancellationToken cancellationToken);

    Task<Result<SemesterDto>> UpdateSemesterAsync(Guid id, SaveSemesterRequest request, CancellationToken cancellationToken);

    Task<Result> DeleteSemesterAsync(Guid id, CancellationToken cancellationToken);

    /// <summary>Archives the semester and all its modules (read-only, still reportable).</summary>
    Task<Result<SemesterArchiveResultDto>> ArchiveSemesterAsync(Guid id, CancellationToken cancellationToken);
}
