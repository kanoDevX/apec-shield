using System.Text.Json;
using ApecShield.Application.Common;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Common;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Questions.Keys;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Ai.Import;
using ApecShield.Infrastructure.Bank;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai.Assist;

/// <summary>
/// <see cref="IAiAssistService"/>: checks the caller's module permission and the target, counts the quota units, builds
/// the request body here — in the teacher's own scope, so permissions and row-level security apply — and queues the job.
/// Only question content (and, for essays, pseudonymised and scrubbed answers) is ever sent. Each request is audited
/// with its type and size, never its content.
/// </summary>
internal sealed class AiAssistService(
    ApecShieldDbContext db,
    OwnedContent owned,
    IBankAccessPolicy bank,
    AiImportFileStore files,
    AiJobRegistry registry,
    QualityReviewBuilder quality,
    EssayAssistBuilder essays,
    IAiQuota quota,
    IPseudonymizer pseudonymizer,
    IAuditLogger audit,
    TimeProvider time) : IAiAssistService
{
    private const string ValidationFailedCode = "VALIDATION_FAILED";

    public async Task<Result<AiQuotedJobDto>> GenerateAsync(AiGenerateRequest request, AiUpload upload,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(upload);
        if (request.Problems() is { Count: > 0 } problems)
        {
            return Error.Validation(ValidationFailedCode, problems);
        }

        var target = await GenerationTargetAsync(request, cancellationToken);
        if (!target.IsSuccess)
        {
            return target.Error;
        }

        var units = AiUnits.Questions(request.Count);
        if (await QuotaProblemAsync(units, cancellationToken) is { } quotaProblem)
        {
            return quotaProblem;
        }

        var stored = await files.SaveAsync(owned.TeacherId, upload, cancellationToken);
        if (!stored.IsSuccess)
        {
            return stored.Error;
        }

        var teacherLanguage = await TeacherLanguageAsync(cancellationToken);
        var language = request.Language ?? LanguageCodes.FromContentLanguage(target.Value ?? teacherLanguage);
        var parameters = new GenerationParameters(request.Count, request.Types, request.DifficultyMix, language,
            stored.Value.OriginalFileName, request.TopicHint, request.BankCategoryId);
        var job = AiJob.QueueGeneration(owned.TeacherId, request.TestId, stored.Value.Id,
            JsonSerializer.Serialize(parameters, AiJson.Options), units, teacherLanguage, time.GetUtcNow());
        db.AiJobs.Add(job); // assigns the id the audit record refers to
        Audit(job, new { Questions = request.Count, stored.Value.SizeBytes, stored.Value.DetectedContentType, request.BankCategoryId });
        try
        {
            return new AiQuotedJobDto(await registry.AddAsync(job, cancellationToken), units);
        }
        catch
        {
            await files.DiscardAsync(stored.Value);
            throw;
        }
    }

    public async Task<Result<AiQuotedJobDto>> TranslateAsync(AiTranslateRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var source = await TranslationSourceAsync(request, cancellationToken);
        if (!source.IsSuccess)
        {
            return source.Error;
        }

        var (test, questions) = source.Value;
        var target = LanguageCodes.ToContentLanguage(request.TargetLanguage);
        if (target == test.Language)
        {
            return Error.Validation(AiErrors.SameLanguage, [new FieldError("targetLanguage", AiErrors.SameLanguage)]);
        }

        var from = LanguageCodes.FromContentLanguage(test.Language);
        var to = LanguageCodes.FromContentLanguage(target);
        var job = AiJob.QueuePrepared(AiJobType.Translation, owned.TeacherId, test.Id, targetId: null,
            AiUnits.Questions(questions.Count), await TeacherLanguageAsync(cancellationToken), time.GetUtcNow(),
            JsonSerializer.Serialize(new TranslationParameters(from, to), AiJson.Options));
        return await QueueAsync(job, (jobId, map) => new TranslationRequest(jobId, from, to,
            questions.ConvertAll(q => AiAssistContent.Translation(q, map.Add(PseudonymKind.Question, q.Id)))),
            new { Questions = questions.Count, TargetLanguage = to }, cancellationToken);
    }

    public async Task<Result<AiQuotedJobDto>> ReviewQualityAsync(AiQualityReviewRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await registry.PendingAsync(AiJobType.QualityReview, request.TestId, cancellationToken) is { } pending)
        {
            return new AiQuotedJobDto(pending, 0);
        }

        var language = await TeacherLanguageAsync(cancellationToken);
        var body = await quality.BuildAsync(request.TestId, LanguageCodes.FromContentLanguage(language), cancellationToken);
        if (!body.IsSuccess)
        {
            return body.Error;
        }

        var job = AiJob.QueuePrepared(AiJobType.QualityReview, owned.TeacherId, request.TestId, request.TestId, 1, language,
            time.GetUtcNow());
        return await QueueAsync(job, body.Value, new { Questions = body.Value.QuestionCount }, cancellationToken);
    }

    public async Task<Result<AiQuotedJobDto>> AssistEssaysAsync(AiEssayAssistRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        if (await registry.PendingAsync(AiJobType.EssayAssist, request.QuestionId, cancellationToken) is { } pending)
        {
            return new AiQuotedJobDto(pending, 0);
        }

        var language = await TeacherLanguageAsync(cancellationToken);
        var body = await essays.BuildAsync(request, LanguageCodes.FromContentLanguage(language), cancellationToken);
        if (!body.IsSuccess)
        {
            return body.Error;
        }

        var job = AiJob.QueuePrepared(AiJobType.EssayAssist, owned.TeacherId, request.TestId, request.QuestionId,
            AiUnits.Essays(body.Value.QuestionCount), language, time.GetUtcNow());
        return await QueueAsync(job, body.Value, new { Essays = body.Value.QuestionCount }, cancellationToken);
    }

    public async Task<Result<AiQuotedJobDto>> ProposeCalculatedAsync(AiCalculatedVariantsRequest request,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var tests = owned.Tests(ModulePermission.EditContent, includeArchived: false);
        var question = await db.Questions.AsNoTracking()
            .SingleOrDefaultAsync(q => q.Id == request.QuestionId && tests.Any(t => t.Id == q.TestId), cancellationToken);
        if (question is null)
        {
            return Error.NotFound(AiErrors.QuestionNotFound);
        }

        if (question.Type != QuestionType.Numeric || question.AnswerKey is not NumericKey key)
        {
            return Error.Validation(AiErrors.NotNumeric, [new FieldError("questionId", AiErrors.NotNumeric)]);
        }

        if (await registry.PendingAsync(AiJobType.CalculatedVariants, question.Id, cancellationToken) is { } pending)
        {
            return new AiQuotedJobDto(pending, 0);
        }

        var language = await TeacherLanguageAsync(cancellationToken);
        var job = AiJob.QueuePrepared(AiJobType.CalculatedVariants, owned.TeacherId, question.TestId, question.Id, 1, language,
            time.GetUtcNow());
        return await QueueAsync(job, (jobId, map) => new CalculatedVariantsRequest(jobId, LanguageCodes.FromContentLanguage(language),
                new CalculatedSource(map.Add(PseudonymKind.Question, question.Id), question.Text, key.Value, key.Tolerance, key.Unit,
                    question.Explanation)),
            new { Questions = 1 }, cancellationToken);
    }

    /// <summary>The draft test's language (or <c>null</c> for a bank category), or why the target cannot be used.</summary>
    private async Task<Result<ContentLanguage?>> GenerationTargetAsync(AiGenerateRequest request, CancellationToken cancellationToken)
    {
        if (request.TestId is not { } testId)
        {
            var categoryId = request.BankCategoryId!.Value;
            return await bank.EditableCategories().AnyAsync(c => c.Id == categoryId, cancellationToken)
                ? (ContentLanguage?)null
                : Error.NotFound(AiErrors.TargetNotFound);
        }

        var test = await owned.Tests(ModulePermission.EditContent, includeArchived: false).AsNoTracking()
            .Where(t => t.Id == testId).Select(t => new { t.Id, t.Status, t.Language }).SingleOrDefaultAsync(cancellationToken);
        if (test is null)
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        return test.Status != TestStatus.Draft || await owned.HasAttemptsAsync(test.Id, cancellationToken)
            ? Error.Conflict(AiErrors.TestNotEditable, "Questions can be generated into draft tests without attempts only.")
            : test.Language;
    }

    /// <summary>The fixed questions to translate and their test (draw pools come from the bank and are not translated).</summary>
    private async Task<Result<(Test Test, List<Question> Questions)>> TranslationSourceAsync(AiTranslateRequest request,
        CancellationToken cancellationToken)
    {
        var tests = owned.Tests(ModulePermission.EditContent, includeArchived: false);
        Guid testId;
        List<Guid>? ids = null;
        if (request.TestId is { } id)
        {
            testId = id;
        }
        else
        {
            ids = request.QuestionIds!.Distinct().ToList();
            var testIds = await db.Questions.Where(q => ids.Contains(q.Id) && tests.Any(t => t.Id == q.TestId))
                .Select(q => new { q.Id, q.TestId }).ToListAsync(cancellationToken);
            if (testIds.Count != ids.Count)
            {
                return Error.NotFound(AiErrors.QuestionNotFound);
            }

            if (testIds.Select(q => q.TestId).Distinct().Count() > 1)
            {
                return Error.Validation(AiErrors.QuestionsMixedTests, [new FieldError("questionIds", AiErrors.QuestionsMixedTests)]);
            }

            testId = testIds[0].TestId;
        }

        var test = await tests.AsNoTracking().Include(t => t.Questions).ThenInclude(q => q.Options).AsSplitQuery()
            .SingleOrDefaultAsync(t => t.Id == testId, cancellationToken);
        if (test is null)
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        var questions = AiAssistContent.Ordered(test.FixedQuestions.Where(q => ids is null || ids.Contains(q.Id)));
        return questions.Count == 0
            ? Error.Conflict(AiErrors.NothingToTranslate, "There are no questions of the test's own to translate.")
            : (test, questions);
    }

    private Task<Result<AiQuotedJobDto>> QueueAsync<TBody>(AiJob job, Func<Guid, PseudonymMap, TBody> body, object size,
        CancellationToken cancellationToken) =>
        QueueAsync(job, new PreparedBody(map => JsonSerializer.Serialize(body(job.Id, map), AiJson.Options), 0), size,
            cancellationToken);

    private async Task<Result<AiQuotedJobDto>> QueueAsync(AiJob job, PreparedBody body, object size, CancellationToken cancellationToken)
    {
        if (await QuotaProblemAsync(job.QuotaUnits, cancellationToken) is { } problem)
        {
            return problem;
        }

        db.AiJobs.Add(job); // assigns the id the request body carries
        var map = new PseudonymMap(pseudonymizer);
        job.Prepare(body.Build(job.Id, map), map.ToJson());
        Audit(job, size);
        var id = await registry.AddAsync(job, cancellationToken);
        return new AiQuotedJobDto(id, id == job.Id ? job.QuotaUnits : 0);
    }

    private async Task<Error?> QuotaProblemAsync(int units, CancellationToken cancellationToken)
    {
        var status = await quota.GetAsync(owned.TeacherId, cancellationToken);
        return status.Allows(units) ? null : Error.TooManyRequests(AiErrors.QuotaInsufficient);
    }

    private void Audit(AiJob job, object size) =>
        audit.Add(AuditActions.AiRequested, nameof(AiJob), job.Id.ToString(),
            new { Type = job.Type.ToString(), job.TestId, job.TargetId, Units = job.QuotaUnits, Size = size });

    private Task<ContentLanguage> TeacherLanguageAsync(CancellationToken cancellationToken)
    {
        var teacherId = owned.TeacherId;
        return db.Users.Where(u => u.Id == teacherId).Select(u => u.PreferredLanguage).SingleAsync(cancellationToken);
    }
}
