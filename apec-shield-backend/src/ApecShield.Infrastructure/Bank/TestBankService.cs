using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Bank;
using ApecShield.Application.Features.Questions;
using ApecShield.Domain.Bank;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Bank;

internal sealed class TestBankService(
    ApecShieldDbContext db,
    OwnedContent owned,
    IBankAccessPolicy access,
    BankMapper mapper,
    DrawPoolResolver pools,
    IBankQuestionService bankQuestions,
    TimeProvider time,
    IAuditLogger audit) : ITestBankService
{
    public const string DuplicateCode = "TEST_BANK_QUESTION_DUPLICATE";

    private static readonly Error TestNotFound = Error.NotFound(TestService.NotFoundCode);
    private static readonly Error QuestionNotFound = Error.NotFound(QuestionService.NotFoundCode);

    /// <summary>Creates version 1 from a test question; a draft's question is then linked to that version.</summary>
    public async Task<Result<BankQuestionDto>> SaveToBankAsync(Guid testId, Guid questionId, SaveToBankRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var test = await owned.TestWithQuestionsAsync(testId, cancellationToken);
        var question = test?.FixedQuestions.SingleOrDefault(q => q.Id == questionId);
        if (test is null || question is null)
        {
            return test is null ? TestNotFound : QuestionNotFound;
        }

        var category = await access.EditableCategories().SingleOrDefaultAsync(c => c.Id == request.CategoryId, cancellationToken);
        if (category is null)
        {
            return Error.Validation(BankCategoryService.NotFoundCode, [new FieldError("categoryId", BankCategoryService.NotFoundCode)]);
        }

        var content = BankMapper.ContentOf(question);
        var (bankQuestion, version) = BankQuestion.Create(category, content, mapper.SearchText(content), request.Tags,
            access.TeacherId, time.GetUtcNow());
        db.BankQuestions.Add(bankQuestion);
        db.BankQuestionVersions.Add(version);
        if (test.Status == TestStatus.Draft && question.BankQuestionId is null)
        {
            test.LinkQuestionToBank(questionId, BankMapper.RefOf(version));
        }

        audit.Add(AuditActions.BankQuestionCreated, "BankQuestion", bankQuestion.Id.ToString(), new { testId, questionId });
        await db.SaveChangesAsync(cancellationToken);
        return await bankQuestions.GetAsync(bankQuestion.Id, cancellationToken);
    }

    public async Task<Result<IReadOnlyList<TeacherQuestionDto>>> AddFromBankAsync(Guid testId, AddFromBankRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var test = await owned.EditableTestAsync(testId, cancellationToken);
        if (!test.IsSuccess)
        {
            return test.Error;
        }

        var ids = request.BankQuestionIds.ToList();
        var found = await access.ReadableQuestions().AsNoTracking().Where(q => ids.Contains(q.Id) && !q.IsArchived)
            .Select(q => new { q.Id, q.CurrentVersionId }).ToListAsync(cancellationToken);
        var present = test.Value.Questions.Where(q => q.BankQuestionId is not null).Select(q => q.BankQuestionId!.Value).ToHashSet();
        var problems = ids.Select((id, i) => (id, i))
            .Where(x => found.TrueForAll(f => f.Id != x.id) || present.Contains(x.id))
            .Select(x => new FieldError($"bankQuestionIds[{x.i}]", present.Contains(x.id) ? DuplicateCode : BankQuestionService.NotFoundCode))
            .ToList();
        if (problems.Count > 0)
        {
            return Error.Validation("BANK_QUESTIONS_INVALID", problems);
        }

        var versionIds = found.ConvertAll(f => f.CurrentVersionId);
        var versions = await db.BankQuestionVersions.AsNoTracking().Where(v => versionIds.Contains(v.Id))
            .ToDictionaryAsync(v => v.BankQuestionId, cancellationToken);
        var added = ids.ConvertAll(id => test.Value.AddQuestionFromBank(versions[id].ToContent(), BankMapper.RefOf(versions[id])));

        audit.Add(AuditActions.TestQuestionsAddedFromBank, "Test", testId.ToString(), new { count = added.Count });
        await db.SaveChangesAsync(cancellationToken);
        return added.ConvertAll(QuestionMapper.ToDto);
    }

    public async Task<Result<TeacherQuestionDto>> UpdateToCurrentAsync(Guid testId, Guid questionId, CancellationToken cancellationToken)
    {
        var test = await owned.EditableTestAsync(testId, cancellationToken);
        if (!test.IsSuccess)
        {
            return test.Error;
        }

        var question = test.Value.FixedQuestions.SingleOrDefault(q => q.Id == questionId);
        if (question?.BankQuestionId is not { } bankQuestionId)
        {
            return question is null ? QuestionNotFound : Error.Validation("QUESTION_NOT_FROM_BANK");
        }

        var currentId = await access.ReadableQuestions().Where(q => q.Id == bankQuestionId)
            .Select(q => (Guid?)q.CurrentVersionId).SingleOrDefaultAsync(cancellationToken);
        if (currentId is null)
        {
            return Error.NotFound(BankQuestionService.NotFoundCode);
        }

        if (question.BankQuestionVersionId != currentId)
        {
            var version = await db.BankQuestionVersions.AsNoTracking().SingleAsync(v => v.Id == currentId, cancellationToken);
            test.Value.ReplaceQuestionFromBank(questionId, version.ToContent(), BankMapper.RefOf(version));
            audit.Add(AuditActions.TestQuestionUpdatedFromBank, "Test", testId.ToString(), new { questionId, version = version.VersionNo });
            await db.SaveChangesAsync(cancellationToken);
        }

        return QuestionMapper.ToDto(question);
    }

    public async Task<Result<IReadOnlyList<DrawRuleDto>>> DrawRulesAsync(Guid testId, CancellationToken cancellationToken)
    {
        var test = await owned.TestWithQuestionsAsync(testId, cancellationToken);
        return test is null ? TestNotFound : Result<IReadOnlyList<DrawRuleDto>>.Success(await DtosAsync(test, cancellationToken));
    }

    public Task<Result<DrawRuleDto>> AddDrawRuleAsync(Guid testId, SaveDrawRuleRequest request, CancellationToken cancellationToken) =>
        SaveRuleAsync(testId, request, (test, settings) => test.AddDrawRule(settings), cancellationToken);

    public Task<Result<DrawRuleDto>> UpdateDrawRuleAsync(Guid testId, Guid ruleId, SaveDrawRuleRequest request,
        CancellationToken cancellationToken) =>
        SaveRuleAsync(testId, request, (test, settings) =>
        {
            test.UpdateDrawRule(ruleId, settings);
            return test.DrawRules.Single(r => r.Id == ruleId);
        }, cancellationToken);

    public async Task<Result> RemoveDrawRuleAsync(Guid testId, Guid ruleId, CancellationToken cancellationToken)
    {
        var test = await owned.EditableTestAsync(testId, cancellationToken);
        if (!test.IsSuccess)
        {
            return Result.Failure(test.Error);
        }

        if (test.Value.DrawRules.All(r => r.Id != ruleId))
        {
            return Result.Failure(Error.NotFound("DRAW_RULE_NOT_FOUND"));
        }

        test.Value.RemoveDrawRule(ruleId);
        audit.Add(AuditActions.TestDrawRulesChanged, "Test", testId.ToString(), new { removed = ruleId });
        await db.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }

    private async Task<Result<DrawRuleDto>> SaveRuleAsync(Guid testId, SaveDrawRuleRequest request,
        Func<Test, DrawRuleSettings, TestDrawRule> change, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var test = await owned.EditableTestAsync(testId, cancellationToken);
        if (!test.IsSuccess)
        {
            return test.Error;
        }

        if (!await access.ReadableCategories().AnyAsync(c => c.Id == request.CategoryId, cancellationToken))
        {
            return Error.Validation(BankCategoryService.NotFoundCode, [new FieldError("categoryId", BankCategoryService.NotFoundCode)]);
        }

        var settings = new DrawRuleSettings(request.CategoryId, request.Count, request.IncludeSubcategories, request.Difficulty,
            request.Tags, request.PointsEach, request.BalanceDifficulty);
        var rule = change(test.Value, settings);
        await db.SaveChangesAsync(cancellationToken); // assigns the id of a new rule
        audit.Add(AuditActions.TestDrawRulesChanged, "Test", testId.ToString(), new { ruleId = rule.Id });
        await db.SaveChangesAsync(cancellationToken);
        return (await DtosAsync(test.Value, cancellationToken)).Single(r => r.Id == rule.Id);
    }

    private async Task<List<DrawRuleDto>> DtosAsync(Test test, CancellationToken cancellationToken)
    {
        var resolved = await pools.CandidatesAsync(test, cancellationToken);
        var categoryIds = test.DrawRules.Select(r => r.CategoryId).Distinct().ToList();
        var names = await access.ReadableCategories().Where(c => categoryIds.Contains(c.Id))
            .ToDictionaryAsync(c => c.Id, c => c.Name, cancellationToken);
        // Once published, a rule draws from its frozen pool; before that, from what the bank holds now.
        var frozen = test.Status == TestStatus.Draft
            ? null
            : test.Questions.Where(q => q.DrawRuleId is not null).GroupBy(q => q.DrawRuleId!.Value).ToDictionary(g => g.Key, g => g.Count());
        return resolved.Select(p => new DrawRuleDto(p.Rule.Id, p.Rule.CategoryId, names.GetValueOrDefault(p.Rule.CategoryId),
                p.Rule.Count, p.Rule.IncludeSubcategories, p.Rule.Difficulty, p.Rule.Tags, p.Rule.PointsEach, p.Rule.BalanceDifficulty,
                p.Rule.OrderIndex, frozen?.GetValueOrDefault(p.Rule.Id) ?? p.Candidates.Count,
                frozen is null ? DrawPoolResolver.Warning(p) : null))
            .ToList();
    }
}
