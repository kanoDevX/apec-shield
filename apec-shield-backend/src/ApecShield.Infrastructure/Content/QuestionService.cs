using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Questions;
using ApecShield.Domain.Common;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Persistence;

namespace ApecShield.Infrastructure.Content;

internal sealed class QuestionService(
    ApecShieldDbContext db,
    OwnedContent owned,
    QuestionMapper mapper,
    IAuditLogger audit) : IQuestionService
{
    public const string NotFoundCode = "QUESTION_NOT_FOUND";

    private static readonly Error TestNotFound = Error.NotFound(TestService.NotFoundCode);
    private static readonly Error NotFound = Error.NotFound(NotFoundCode);

    public async Task<Result<IReadOnlyList<TeacherQuestionDto>>> ListAsync(Guid testId, CancellationToken cancellationToken)
    {
        var test = await owned.TestWithQuestionsAsync(testId, cancellationToken);
        return test is null ? TestNotFound : Result<IReadOnlyList<TeacherQuestionDto>>.Success(Ordered(test));
    }

    public async Task<Result<TeacherQuestionDto>> GetAsync(Guid testId, Guid questionId, CancellationToken cancellationToken)
    {
        var test = await owned.TestWithQuestionsAsync(testId, cancellationToken);
        if (test is null)
        {
            return TestNotFound;
        }

        var question = test.FixedQuestions.SingleOrDefault(q => q.Id == questionId);
        return question is null ? NotFound : QuestionMapper.ToDto(question);
    }

    public async Task<Result<TeacherQuestionDto>> CreateAsync(Guid testId, SaveQuestionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var test = await EditableTestAsync(testId, cancellationToken);
        if (!test.IsSuccess)
        {
            return test.Error;
        }

        var content = await mapper.ToContentAsync(request, owned.TeacherId, QuestionSource.Manual, cancellationToken);
        if (!content.IsSuccess)
        {
            return content.Error;
        }

        var question = test.Value.AddQuestion(content.Value);
        await db.SaveChangesAsync(cancellationToken);
        return QuestionMapper.ToDto(question);
    }

    public async Task<Result<TeacherQuestionDto>> UpdateAsync(Guid testId, Guid questionId, SaveQuestionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var test = await EditableTestAsync(testId, cancellationToken);
        if (!test.IsSuccess)
        {
            return test.Error;
        }

        var question = test.Value.Questions.SingleOrDefault(q => q.Id == questionId);
        if (question is null)
        {
            return NotFound;
        }

        if (RowVersions.Expect(db.Entry(question), request.RowVersion) is { } versionError)
        {
            return versionError;
        }

        var content = await mapper.ToContentAsync(request, owned.TeacherId, question.Source, cancellationToken);
        if (!content.IsSuccess)
        {
            return content.Error;
        }

        test.Value.UpdateQuestion(questionId, content.Value);
        await db.SaveChangesAsync(cancellationToken);
        return QuestionMapper.ToDto(question);
    }

    public async Task<Result> DeleteAsync(Guid testId, Guid questionId, CancellationToken cancellationToken)
    {
        var test = await EditableTestAsync(testId, cancellationToken);
        if (!test.IsSuccess)
        {
            return Result.Failure(test.Error);
        }

        if (test.Value.Questions.All(q => q.Id != questionId))
        {
            return Result.Failure(NotFound);
        }

        test.Value.RemoveQuestion(questionId);
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    public async Task<Result<IReadOnlyList<TeacherQuestionDto>>> ReorderAsync(Guid testId, ReorderQuestionsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var test = await EditableTestAsync(testId, cancellationToken);
        if (!test.IsSuccess)
        {
            return test.Error;
        }

        test.Value.ReorderQuestions(request.QuestionIds);
        await db.SaveChangesAsync(cancellationToken);
        return Result<IReadOnlyList<TeacherQuestionDto>>.Success(Ordered(test.Value));
    }

    public async Task<Result<BulkQuestionsResultDto>> BulkInsertAsync(Guid testId, BulkQuestionsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var test = await EditableTestAsync(testId, cancellationToken);
        if (!test.IsSuccess)
        {
            return test.Error;
        }

        // All or nothing: every item is checked against the domain before anything is saved.
        var problems = new List<FieldError>();
        var created = new List<Question>();
        for (var i = 0; i < request.Questions.Count; i++)
        {
            var content = await mapper.ToContentAsync(request.Questions[i], owned.TeacherId, request.Source, cancellationToken);
            if (!content.IsSuccess)
            {
                problems.Add(new FieldError($"questions[{i}]", content.Error.Code));
                continue;
            }

            try
            {
                created.Add(test.Value.AddQuestion(content.Value));
            }
            catch (DomainException ex)
            {
                problems.Add(new FieldError($"questions[{i}]", ex.Code));
            }
        }

        if (problems.Count > 0)
        {
            db.ChangeTracker.Clear();
            return Error.Validation("QUESTIONS_INVALID", problems);
        }

        audit.Add(AuditActions.QuestionsImported, "Test", testId.ToString(), new { count = created.Count, source = request.Source.ToString() });
        await db.SaveChangesAsync(cancellationToken);
        return new BulkQuestionsResultDto(created.ConvertAll(q => q.Id));
    }

    /// <summary>The teacher's own questions; frozen draw pools are listed with the draw rules, not here.</summary>
    private static List<TeacherQuestionDto> Ordered(Test test) =>
        test.FixedQuestions.OrderBy(q => q.OrderIndex).Select(QuestionMapper.ToDto).ToList();

    private Task<Result<Test>> EditableTestAsync(Guid testId, CancellationToken cancellationToken) =>
        owned.EditableTestAsync(testId, cancellationToken);
}
