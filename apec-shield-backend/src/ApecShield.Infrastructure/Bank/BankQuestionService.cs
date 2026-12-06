using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Paging;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Bank;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Questions;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Bank;

internal sealed class BankQuestionService(
    ApecShieldDbContext db,
    IBankAccessPolicy access,
    QuestionMapper questions,
    BankMapper mapper,
    BankSearch search,
    BankUsageReader usage,
    TimeProvider time,
    IAuditLogger audit) : IBankQuestionService
{
    public const string NotFoundCode = "BANK_QUESTION_NOT_FOUND";
    public const string VersionIndex = "IX_BankQuestionVersions_BankQuestionId_VersionNo";

    private static readonly Error NotFound = Error.NotFound(NotFoundCode);

    public Task<Result<PagedResult<BankQuestionSummaryDto>>> SearchAsync(BankSearchRequest request, CancellationToken cancellationToken) =>
        search.SearchAsync(request, cancellationToken);

    public async Task<Result<BankQuestionDto>> GetAsync(Guid id, CancellationToken cancellationToken)
    {
        var question = await access.ReadableQuestions().AsNoTracking().SingleOrDefaultAsync(q => q.Id == id, cancellationToken);
        if (question is null)
        {
            return NotFound;
        }

        var current = await db.BankQuestionVersions.AsNoTracking().SingleAsync(v => v.Id == question.CurrentVersionId, cancellationToken);
        var canEdit = await access.EditableQuestions().AnyAsync(q => q.Id == id, cancellationToken);
        return BankMapper.ToDto(question, current, canEdit);
    }

    public async Task<Result<BankQuestionDto>> CreateAsync(SaveBankQuestionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var category = await access.EditableCategories().SingleOrDefaultAsync(c => c.Id == request.CategoryId, cancellationToken);
        if (category is null)
        {
            return Error.Validation(BankCategoryService.NotFoundCode, [new FieldError("categoryId", BankCategoryService.NotFoundCode)]);
        }

        var source = request.Source ?? (request.Question.AiConfidence is null ? QuestionSource.Manual : QuestionSource.AiImport);
        var content = await questions.ToContentAsync(request.Question, access.TeacherId, source, cancellationToken);
        if (!content.IsSuccess)
        {
            return content.Error;
        }

        var (question, version) = BankQuestion.Create(category, content.Value, mapper.SearchText(content.Value), request.Tags,
            access.TeacherId, time.GetUtcNow());
        db.BankQuestions.Add(question);
        db.BankQuestionVersions.Add(version);
        audit.Add(AuditActions.BankQuestionCreated, "BankQuestion", question.Id.ToString(), new { categoryId = category.Id });
        await db.SaveChangesAsync(cancellationToken);
        return await GetAsync(question.Id, cancellationToken);
    }

    /// <summary>Saves version N+1 (unless the content is unchanged) and replaces the tags when given.</summary>
    public async Task<Result<BankQuestionDto>> UpdateAsync(Guid id, SaveBankQuestionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var question = await access.EditableQuestions().SingleOrDefaultAsync(q => q.Id == id, cancellationToken);
        if (question is null)
        {
            return NotFound;
        }

        if (RowVersions.Expect(db.Entry(question), request.RowVersion) is { } versionError)
        {
            return versionError;
        }

        var content = await questions.ToContentAsync(request.Question, access.TeacherId, question.Source, cancellationToken);
        if (!content.IsSuccess)
        {
            return content.Error;
        }

        var current = await db.BankQuestionVersions.SingleAsync(v => v.Id == question.CurrentVersionId, cancellationToken);
        var next = question.Revise(current, content.Value, mapper.SearchText(content.Value), access.TeacherId, time.GetUtcNow());
        if (next is not null)
        {
            db.BankQuestionVersions.Add(next);
            audit.Add(AuditActions.BankQuestionRevised, "BankQuestion", id.ToString(), new { version = next.VersionNo });
        }

        if (request.Tags is not null)
        {
            question.SetTags(request.Tags);
        }

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex, VersionIndex))
        {
            db.ChangeTracker.Clear();
            return Error.Conflict("CONCURRENCY_CONFLICT", "Someone saved another version at the same time; reload and retry.");
        }

        return await GetAsync(id, cancellationToken);
    }

    public async Task<Result> ArchiveAsync(Guid id, CancellationToken cancellationToken)
    {
        var result = await BulkAsync(new BulkBankRequest([id], BulkBankAction.Archive), cancellationToken);
        return result.IsSuccess ? Result.Success() : Result.Failure(result.Error);
    }

    /// <summary>All or nothing: every question must be editable by the caller.</summary>
    public async Task<Result<BulkBankResultDto>> BulkAsync(BulkBankRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var ids = request.QuestionIds.ToList();
        var items = await access.EditableQuestions().Where(q => ids.Contains(q.Id)).ToListAsync(cancellationToken);
        if (items.Count != ids.Count)
        {
            return Error.NotFound(NotFoundCode);
        }

        QuestionBankCategory? target = null;
        if (request.Action == BulkBankAction.Move
            && (target = await access.EditableCategories().SingleOrDefaultAsync(c => c.Id == request.CategoryId, cancellationToken)) is null)
        {
            return Error.Validation(BankCategoryService.NotFoundCode, [new FieldError("categoryId", BankCategoryService.NotFoundCode)]);
        }

        foreach (var item in items)
        {
            Apply(item, request, target);
        }

        audit.Add(AuditActions.BankQuestionsBulkChanged, "BankQuestion", null,
            new { action = request.Action, count = items.Count, categoryId = target?.Id });
        await db.SaveChangesAsync(cancellationToken);
        return new BulkBankResultDto(items.Count);
    }

    public async Task<Result<IReadOnlyList<BankVersionSummaryDto>>> VersionsAsync(Guid id, CancellationToken cancellationToken)
    {
        var question = await access.ReadableQuestions().AsNoTracking().SingleOrDefaultAsync(q => q.Id == id, cancellationToken);
        if (question is null)
        {
            return NotFound;
        }

        return await db.BankQuestionVersions.AsNoTracking().Where(v => v.BankQuestionId == id).OrderByDescending(v => v.VersionNo)
            .Select(v => new BankVersionSummaryDto(v.Id, v.VersionNo, v.CreatedByUserId, v.CreatedAt, v.Id == question.CurrentVersionId))
            .ToListAsync(cancellationToken);
    }

    public async Task<Result<BankVersionDto>> VersionAsync(Guid id, int versionNo, CancellationToken cancellationToken)
    {
        var version = await access.ReadableVersions().AsNoTracking()
            .SingleOrDefaultAsync(v => v.BankQuestionId == id && v.VersionNo == versionNo, cancellationToken);
        return version is null ? Error.NotFound("BANK_VERSION_NOT_FOUND") : BankMapper.ToVersionDto(version);
    }

    public async Task<Result<VersionDiffDto>> DiffAsync(Guid id, int? fromVersion, int? toVersion, CancellationToken cancellationToken)
    {
        var current = await access.ReadableQuestions().Where(q => q.Id == id).Select(q => (int?)q.CurrentVersionNo)
            .SingleOrDefaultAsync(cancellationToken);
        if (current is null)
        {
            return NotFound;
        }

        var to = toVersion ?? current.Value;
        var from = fromVersion ?? Math.Max(1, to - 1);
        return await DiffAsync(id, from, to, cancellationToken);
    }

    private async Task<Result<VersionDiffDto>> DiffAsync(Guid id, int fromVersion, int toVersion, CancellationToken cancellationToken)
    {
        var versions = await access.ReadableVersions().AsNoTracking()
            .Where(v => v.BankQuestionId == id && (v.VersionNo == fromVersion || v.VersionNo == toVersion))
            .ToListAsync(cancellationToken);
        var older = versions.Find(v => v.VersionNo == fromVersion);
        var newer = versions.Find(v => v.VersionNo == toVersion);
        return older is null || newer is null ? Error.NotFound("BANK_VERSION_NOT_FOUND") : VersionDiff.Compare(older, newer);
    }

    public async Task<Result<BankUsageDto>> UsageAsync(Guid id, CancellationToken cancellationToken)
    {
        if (!await access.ReadableQuestions().AnyAsync(q => q.Id == id, cancellationToken))
        {
            return NotFound;
        }

        return await usage.ReadAsync(id, cancellationToken);
    }

    private static void Apply(BankQuestion question, BulkBankRequest request, QuestionBankCategory? target)
    {
        switch (request.Action)
        {
            case BulkBankAction.Move:
                question.MoveTo(target!);
                break;
            case BulkBankAction.AddTags:
                question.AddTags(request.Tags ?? []);
                break;
            case BulkBankAction.RemoveTags:
                var removed = BankQuestionTag.NormalizeAll(request.Tags);
                question.SetTags(question.Tags.Select(t => t.Value).Where(t => !removed.Contains(t, StringComparer.Ordinal)).ToList());
                break;
            case BulkBankAction.Archive:
                question.Archive();
                break;
            case BulkBankAction.Restore:
                question.Restore();
                break;
            default:
                throw new ArgumentOutOfRangeException(nameof(request), request.Action, "Unknown bulk action.");
        }
    }
}
