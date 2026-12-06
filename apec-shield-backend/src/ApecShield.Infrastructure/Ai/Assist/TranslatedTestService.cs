using System.Text.Json;
using ApecShield.Application.Common;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Application.Features.Tests;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Common;
using ApecShield.Domain.Modules;
using ApecShield.Domain.Questions;
using ApecShield.Domain.Tests;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai.Assist;

/// <summary>
/// Applies a reviewed translation (F22): a NEW draft test in the same module, with the source test's settings in the
/// target language and the reviewed questions (marked <c>AiTranslated</c>), validated like any question. The source test
/// is never changed. Only the teacher who requested the translation may apply it, and only with EditContent.
/// </summary>
internal sealed class TranslatedTestService(
    ApecShieldDbContext db,
    OwnedContent owned,
    QuestionMapper mapper,
    ITestService tests,
    IAuditLogger audit) : ITranslatedTestService
{
    public async Task<Result<TestDto>> CreateAsync(Guid jobId, CreateTranslatedTestRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var teacherId = owned.TeacherId;
        var job = await db.AiJobs.AsNoTracking().SingleOrDefaultAsync(j => j.Id == jobId && j.RequestedById == teacherId, cancellationToken);
        if (job is null)
        {
            return Error.NotFound(AiErrors.JobNotFound);
        }

        if (job.Type != AiJobType.Translation)
        {
            return Error.Conflict(AiErrors.JobTypeMismatch, "The job is not a translation.");
        }

        if (job.Status != AiJobStatus.Completed
            || JsonSerializer.Deserialize<TranslationParameters>(job.ParametersJson ?? "null", AiJson.Options) is not { } parameters)
        {
            return Error.Conflict(AiErrors.JobNotReady, "The translation has not completed.");
        }

        var source = await owned.Tests(ModulePermission.EditContent, includeArchived: false).AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == job.TestId, cancellationToken);
        if (source is null || !await owned.IsActiveModuleAsync(source.ModuleId, cancellationToken))
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        var language = LanguageCodes.ToContentLanguage(parameters.TargetLanguage);
        var settings = source.CurrentSettings();
        var copy = Test.Create(source.ModuleId, settings with { Title = Title(request.Title, settings.Title, parameters.TargetLanguage), Language = language });
        copy.SetAccessCodeHash(source.AccessCodeHash);
        copy.SetAppealWindow(source.AppealWindowDays);
        if (await AddQuestionsAsync(copy, request.Questions, cancellationToken) is { } problem)
        {
            db.ChangeTracker.Clear();
            return problem;
        }

        db.Tests.Add(copy);
        audit.Add(AuditActions.AiTranslationApplied, "Test", copy.Id.ToString(),
            new { JobId = job.Id, SourceTestId = source.Id, Questions = request.Questions.Count, Language = parameters.TargetLanguage });
        await db.SaveChangesAsync(cancellationToken);
        return await tests.GetAsync(copy.Id, cancellationToken);
    }

    /// <summary>All or nothing: every question is checked against the domain before anything is saved.</summary>
    private async Task<Error?> AddQuestionsAsync(Test copy, IReadOnlyList<Application.Features.Questions.SaveQuestionRequest> questions,
        CancellationToken cancellationToken)
    {
        var problems = new List<FieldError>();
        for (var i = 0; i < questions.Count; i++)
        {
            var content = await mapper.ToContentAsync(questions[i], owned.TeacherId, QuestionSource.AiTranslated, cancellationToken);
            if (!content.IsSuccess)
            {
                problems.Add(new FieldError($"questions[{i}]", content.Error.Code));
                continue;
            }

            try
            {
                copy.AddQuestion(content.Value);
            }
            catch (DomainException ex)
            {
                problems.Add(new FieldError($"questions[{i}]", ex.Code));
            }
        }

        return problems.Count == 0 ? null : Error.Validation("QUESTIONS_INVALID", problems);
    }

    private static string Title(string? requested, string source, string language)
    {
        if (!string.IsNullOrWhiteSpace(requested))
        {
            return requested.Trim();
        }

        var suffix = $" ({language.ToUpperInvariant()})";
        return source.Length + suffix.Length <= DomainLimits.TestTitle ? source + suffix : source;
    }
}
