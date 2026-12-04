using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Exam;

/// <summary>Read model of the student's modules and tests (only assigned modules; published or closed tests).</summary>
public interface IStudentTestCatalog
{
    Task<IReadOnlyList<StudentModuleDto>> ListModulesAsync(Guid studentId, CancellationToken cancellationToken);

    Task<IReadOnlyList<StudentTestSummaryDto>> ListTestsAsync(Guid studentId, Guid? moduleId, CancellationToken cancellationToken);

    Task<Result<StudentTestDetailsDto>> GetTestAsync(Guid studentId, Guid testId, CancellationToken cancellationToken);
}
