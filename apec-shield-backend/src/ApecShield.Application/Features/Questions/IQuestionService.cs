using ApecShield.Application.Common.Results;

namespace ApecShield.Application.Features.Questions;

/// <summary>Questions of the current teacher's tests. Editing is possible only while the test is a draft.</summary>
public interface IQuestionService
{
    Task<Result<IReadOnlyList<TeacherQuestionDto>>> ListAsync(Guid testId, CancellationToken cancellationToken);

    Task<Result<TeacherQuestionDto>> GetAsync(Guid testId, Guid questionId, CancellationToken cancellationToken);

    Task<Result<TeacherQuestionDto>> CreateAsync(Guid testId, SaveQuestionRequest request, CancellationToken cancellationToken);

    Task<Result<TeacherQuestionDto>> UpdateAsync(Guid testId, Guid questionId, SaveQuestionRequest request,
        CancellationToken cancellationToken);

    Task<Result> DeleteAsync(Guid testId, Guid questionId, CancellationToken cancellationToken);

    Task<Result<IReadOnlyList<TeacherQuestionDto>>> ReorderAsync(Guid testId, ReorderQuestionsRequest request,
        CancellationToken cancellationToken);

    Task<Result<BulkQuestionsResultDto>> BulkInsertAsync(Guid testId, BulkQuestionsRequest request, CancellationToken cancellationToken);
}
