using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Bank;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Questions;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Bank;

/// <summary>
/// Bank search. Text search is a <c>LIKE</c> over the plain search text (escaped input; SQL Server Express and
/// LocalDB have no full-text search, and the database collation makes it case- and accent-insensitive).
/// </summary>
internal sealed class BankSearch(ApecShieldDbContext db, IBankAccessPolicy access, OwnedContent owned, BankMapper mapper)
{
    public async Task<Result<PagedResult<BankQuestionSummaryDto>>> SearchAsync(BankSearchRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var questions = access.ReadableQuestions();
        if (!request.IncludeArchived)
        {
            questions = questions.Where(q => !q.IsArchived);
        }

        if (request.CategoryId is { } categoryId)
        {
            var root = await access.ReadableCategories().AsNoTracking().SingleOrDefaultAsync(c => c.Id == categoryId, cancellationToken);
            if (root is null)
            {
                return Error.NotFound(BankCategoryService.NotFoundCode);
            }

            var categories = access.Subtree(root, request.IncludeSubcategories);
            questions = questions.Where(q => categories.Any(c => c.Id == q.CategoryId));
        }

        questions = Filter(questions, request);
        var page = new PageRequest(request.Page, request.PageSize);
        var total = await questions.CountAsync(cancellationToken);
        var rows = await questions.AsNoTracking()
            .OrderByDescending(q => q.UpdatedAt ?? q.CreatedAt).ThenBy(q => q.Id)
            .Skip(page.Skip).Take(page.SafePageSize)
            .Select(q => new
            {
                Question = q,
                Text = db.BankQuestionVersions.Where(v => v.Id == q.CurrentVersionId).Select(v => v.Text).FirstOrDefault(),
            })
            .ToListAsync(cancellationToken);

        var items = rows.ConvertAll(r => new BankQuestionSummaryDto(
            r.Question.Id, r.Question.CategoryId, r.Question.Type, r.Question.Difficulty, mapper.Preview(r.Text ?? string.Empty),
            r.Question.Tags.Select(t => t.Value).Order(StringComparer.Ordinal).ToList(), r.Question.CurrentVersionNo,
            r.Question.Source, r.Question.IsArchived, r.Question.UpdatedAt ?? r.Question.CreatedAt));
        return new PagedResult<BankQuestionSummaryDto>(items, page.SafePage, page.SafePageSize, total);
    }

    private IQueryable<BankQuestion> Filter(IQueryable<BankQuestion> questions, BankSearchRequest request)
    {
        if (!string.IsNullOrWhiteSpace(request.Query))
        {
            var pattern = LikePatterns.Contains(request.Query.Trim().ToLowerInvariant());
            questions = questions.Where(q => EF.Functions.Like(q.SearchText, pattern, LikePatterns.Escape));
        }

        if (request.Type is { } type)
        {
            questions = questions.Where(q => q.Type == type);
        }

        if (request.Difficulty is { } difficulty)
        {
            questions = questions.Where(q => q.Difficulty == difficulty);
        }

        foreach (var tag in BankQuestionTag.NormalizeAll(request.Tags))
        {
            questions = questions.Where(q => q.Tags.Any(t => t.Value == tag));
        }

        if (request.UsedInTest is { } used)
        {
            var tests = owned.Tests();
            questions = questions.Where(q =>
                db.Questions.Any(t => t.BankQuestionId == q.Id && tests.Any(x => x.Id == t.TestId)) == used);
        }

        if (request.CreatedByAi is { } ai)
        {
            var aiSources = QuestionSourceRules.Ai;
            questions = ai ? questions.Where(q => aiSources.Contains(q.Source)) : questions.Where(q => !aiSources.Contains(q.Source));
        }

        return questions;
    }
}
