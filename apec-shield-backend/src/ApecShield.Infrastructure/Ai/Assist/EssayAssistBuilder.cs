using System.Text.Json;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Questions.Answers;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai.Assist;

/// <summary>
/// Body of essay assist (F24). Each essay is referenced by its attempt's pseudonym and scrubbed before it leaves the
/// server: e-mail addresses, links, IINs, phone numbers and the names and user names of the test's students and of the
/// teacher are replaced by placeholders (<see cref="EssayPiiScrubber"/>). No name, user name or id is sent.
/// </summary>
internal sealed class EssayAssistBuilder(ApecShieldDbContext db, OwnedContent owned)
{
    public async Task<Result<PreparedBody>> BuildAsync(AiEssayAssistRequest request, string language, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tests = owned.Tests(ModulePermission.Grade);
        var question = await db.Questions.AsNoTracking()
            .SingleOrDefaultAsync(q => q.Id == request.QuestionId && q.TestId == request.TestId && tests.Any(t => t.Id == q.TestId),
                cancellationToken);
        if (question is null)
        {
            return Error.NotFound(AiErrors.QuestionNotFound);
        }

        if (question.Type != QuestionType.Essay)
        {
            return Error.Validation(AiErrors.NotEssay, [new FieldError("questionId", AiErrors.NotEssay)]);
        }

        var essays = await EssaysAsync(request, cancellationToken);
        if (essays.Count == 0)
        {
            return Error.Conflict(AiErrors.NoEssays, "There are no answered essays to assess.");
        }

        if (essays.Count > AiEssayAssistRequest.MaxEssays)
        {
            return Error.Conflict(AiErrors.TooManyEssays,
                $"At most {AiEssayAssistRequest.MaxEssays} essays per request; choose the attempts (attemptIds).");
        }

        var names = await NamesAsync(request.TestId, cancellationToken);
        var rubric = (question.AnswerKey as EssayKey)?.Rubric;
        return new PreparedBody((jobId, map) => JsonSerializer.Serialize(new EssayAssistRequest(jobId, language, question.Text, rubric,
            question.Points, essays.ConvertAll(e => new EssayItem(map.Add(PseudonymKind.Attempt, e.AttemptId),
                EssayPiiScrubber.Scrub(e.Text, names)))), AiJson.Options), essays.Count);
    }

    /// <summary>
    /// Answered essays of finished, non-practice attempts: the chosen attempts, or else those not graded by hand yet.
    /// </summary>
    private async Task<List<(Guid AttemptId, string Text)>> EssaysAsync(AiEssayAssistRequest request, CancellationToken cancellationToken)
    {
        var finished = AttemptStatusRules.Finished;
        var testId = request.TestId;
        var questionId = request.QuestionId;
        var rows = db.AttemptQuestions.AsNoTracking().Where(q => q.QuestionId == questionId && q.AnsweredAt != null
            && db.Attempts.Any(a => a.Id == q.AttemptId && a.TestId == testId && !a.IsPractice && finished.Contains(a.Status)));
        if (request.AttemptIds is { Count: > 0 } chosen)
        {
            var ids = chosen.Distinct().ToList();
            rows = rows.Where(q => ids.Contains(q.AttemptId));
        }
        else
        {
            rows = rows.Where(q => !q.ManuallyGraded);
        }

        var answers = await rows.Select(q => new { q.AttemptId, q.Answer }).ToListAsync(cancellationToken);
        return answers.Where(a => a.Answer is EssayAnswer { Text: { } text } && !string.IsNullOrWhiteSpace(text))
            .Select(a => (a.AttemptId, ((EssayAnswer)a.Answer!).Text))
            .OrderBy(a => a.AttemptId).ToList();
    }

    /// <summary>Names and user names of everyone who took the test, and of the teacher.</summary>
    private async Task<System.Text.RegularExpressions.Regex?> NamesAsync(Guid testId, CancellationToken cancellationToken)
    {
        var teacherId = owned.TeacherId;
        var students = db.Attempts.Where(a => a.TestId == testId).Select(a => a.StudentId);
        var people = await db.Users.AsNoTracking().Where(u => u.Id == teacherId || students.Contains(u.Id))
            .Select(u => new { u.FullName, u.UserName }).ToListAsync(cancellationToken);
        return EssayPiiScrubber.NamePattern(people.SelectMany(p => new[] { p.FullName, p.UserName }));
    }
}
