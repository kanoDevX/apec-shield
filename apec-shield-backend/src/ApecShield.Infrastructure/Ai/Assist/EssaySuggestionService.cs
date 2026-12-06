using System.Text.Json;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Application.Features.Results;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Common;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai.Assist;

/// <summary>
/// AI essay suggestions for graders (Grade permission). A suggestion never grades anything by itself: accepting it runs
/// the normal manual grading with the teacher's points and the teacher's own comment (never the AI justification).
/// </summary>
internal sealed class EssaySuggestionService(
    ApecShieldDbContext db,
    OwnedContent owned,
    ITeacherResultsService results,
    IAuditLogger audit,
    TimeProvider time) : IEssaySuggestionService
{
    private const string PointsInvalidCode = "ESSAY_SUGGESTION_POINTS_INVALID";

    public async Task<Result<IReadOnlyList<EssaySuggestionDto>>> ListAsync(Guid testId, Guid? questionId, CancellationToken cancellationToken)
    {
        if (!await owned.Tests(ModulePermission.Grade).AnyAsync(t => t.Id == testId, cancellationToken))
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        var query = db.EssaySuggestions.AsNoTracking().Where(s => s.TestId == testId);
        if (questionId is { } id)
        {
            query = query.Where(s => s.QuestionId == id);
        }

        var suggestions = await query.OrderBy(s => s.QuestionId).ThenBy(s => s.AttemptId).ThenByDescending(s => s.CreatedAt)
            .ToListAsync(cancellationToken);
        return suggestions.ConvertAll(ToDto);
    }

    public async Task<Result<EssaySuggestionDto>> AcceptAsync(Guid suggestionId, AcceptEssaySuggestionRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tests = owned.Tests(ModulePermission.Grade);
        var suggestion = await db.EssaySuggestions.AsNoTracking()
            .SingleOrDefaultAsync(s => s.Id == suggestionId && tests.Any(t => t.Id == s.TestId), cancellationToken);
        if (suggestion is null)
        {
            return Error.NotFound(AiErrors.SuggestionNotFound);
        }

        if (suggestion.IsAccepted)
        {
            return Error.Conflict("ESSAY_SUGGESTION_ALREADY_ACCEPTED", "The suggestion has already been accepted.");
        }

        var points = request.Points ?? suggestion.SuggestedPoints;
        if (points < 0 || points > suggestion.MaxPoints)
        {
            return Error.Validation(PointsInvalidCode, [new FieldError("points", "OUT_OF_RANGE")]);
        }

        var graded = await results.GradeAsync(suggestion.AttemptId,
            new GradeAttemptRequest([new GradeItemRequest(suggestion.QuestionId, points, request.Comment)]), cancellationToken);
        if (!graded.IsSuccess)
        {
            return graded.Error;
        }

        // Grading runs in its own locked unit of work (which resets the change tracker), so the suggestion is loaded again.
        suggestion = await db.EssaySuggestions.SingleAsync(s => s.Id == suggestionId, cancellationToken);
        suggestion.Accept(points, owned.TeacherId, time.GetUtcNow());
        audit.Add(AuditActions.EssaySuggestionAccepted, nameof(EssaySuggestion), suggestion.Id.ToString(),
            new { suggestion.AttemptId, suggestion.QuestionId, suggestion.SuggestedPoints, AcceptedPoints = points });
        await db.SaveChangesAsync(cancellationToken);
        return ToDto(suggestion);
    }

    private static EssaySuggestionDto ToDto(EssaySuggestion s) =>
        new(s.Id, s.AttemptId, s.QuestionId, s.SuggestedPoints, s.MaxPoints, s.Justification,
            JsonSerializer.Deserialize<List<RubricMatchDto>>(s.RubricMatchesJson, DomainJson.Options) ?? [],
            s.FlagsJson is null ? [] : JsonSerializer.Deserialize<List<string>>(s.FlagsJson, DomainJson.Options) ?? [],
            s.CreatedAt, s.AcceptedAt, s.AcceptedPoints);
}
