using System.Text.Json;
using ApecShield.Application.Common;
using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Attempts;
using ApecShield.Domain.Files;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Ai.Requests;
using ApecShield.Infrastructure.Files;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai;

/// <summary>
/// Loads what a job needs (in the dispatcher's system scope) and builds the request body. Returns <c>null</c> when
/// the input no longer exists (file deleted by retention, attempt voided), which fails the job.
/// </summary>
internal sealed class AiRequestLoader(ApecShieldDbContext db, IPseudonymizer pseudonymizer, IFileStorage storage)
{
    private const string EmptyMap = "{}";

    public Task<PreparedAiRequest?> PrepareAsync(AiJob job, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(job);
        return job.Type switch
        {
            AiJobType.QuestionImport => ImportAsync(job, cancellationToken),
            AiJobType.AttemptAnalysis => AttemptAsync(job, cancellationToken),
            AiJobType.CohortAnalysis => CohortAsync(job, cancellationToken),
            AiJobType.QuestionGeneration => GenerationAsync(job, cancellationToken),
            _ => Task.FromResult(Prepared(job)),
        };
    }

    /// <summary>JSON jobs carry the body built in the teacher's request; it is sent as it is.</summary>
    private static PreparedAiRequest? Prepared(AiJob job) =>
        job is { RequestJson: { } body, PseudonymMapJson: { } map }
            ? new PreparedAiRequest(map, (client, ct) => client.SubmitPreparedAsync(job.Type, job.Id, body, ct))
            : null;

    private async Task<PreparedAiRequest?> GenerationAsync(AiJob job, CancellationToken cancellationToken)
    {
        var parameters = JsonSerializer.Deserialize<GenerationParameters>(job.ParametersJson ?? "null", AiJson.Options);
        if (parameters is null || await ReadInputAsync(job, cancellationToken) is not { } input)
        {
            return null;
        }

        var meta = new GenerationMeta(job.Id, parameters.Language, parameters.Count, parameters.Types, parameters.DifficultyMix,
            parameters.TopicHint, parameters.FileName);
        return new PreparedAiRequest(EmptyMap,
            (client, ct) => client.SubmitGenerationAsync(meta, input.Bytes, input.ContentType, ct));
    }

    /// <summary>The uploaded file of an import or generation job, or <c>null</c> when retention already deleted it.</summary>
    private async Task<(byte[] Bytes, string ContentType)?> ReadInputAsync(AiJob job, CancellationToken cancellationToken)
    {
        var file = job.InputFileId is { } fileId
            ? await db.StoredFiles.AsNoTracking()
                .SingleOrDefaultAsync(f => f.Id == fileId && f.Purpose == FilePurpose.AiImport, cancellationToken)
            : null;
        if (file is null)
        {
            return null;
        }

        try
        {
            await using var stream = storage.OpenRead(file.StoredName);
            using var buffer = new MemoryStream((int)file.SizeBytes);
            await stream.CopyToAsync(buffer, cancellationToken);
            return (buffer.ToArray(), file.DetectedContentType);
        }
        catch (FileNotFoundException)
        {
            return null;
        }
        catch (DirectoryNotFoundException)
        {
            return null;
        }
    }

    private async Task<PreparedAiRequest?> ImportAsync(AiJob job, CancellationToken cancellationToken)
    {
        var testLanguage = await db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly)
            .Where(t => t.Id == job.TestId).Select(t => (Domain.Common.ContentLanguage?)t.Language)
            .SingleOrDefaultAsync(cancellationToken);
        var parameters = JsonSerializer.Deserialize<ImportParameters>(job.ParametersJson ?? "null", AiJson.Options);
        if (testLanguage is null || parameters is null || await ReadInputAsync(job, cancellationToken) is not { } input)
        {
            return null;
        }

        var meta = new ImportMeta(job.Id, LanguageCodes.FromContentLanguage(job.Language),
            LanguageCodes.FromContentLanguage(testLanguage.Value), parameters.SuggestAnswers, parameters.DefaultPoints,
            parameters.FileName);
        return new PreparedAiRequest(EmptyMap,
            (client, ct) => client.SubmitImportAsync(meta, input.Bytes, input.ContentType, ct));
    }

    private async Task<PreparedAiRequest?> AttemptAsync(AiJob job, CancellationToken cancellationToken)
    {
        var attempt = await db.Attempts.AsNoTracking().Include(a => a.Questions)
            .SingleOrDefaultAsync(a => a.Id == job.TargetId, cancellationToken);
        if (attempt is null || !attempt.Status.IsFinished())
        {
            return null;
        }

        var test = await db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).AsNoTracking()
            .SingleAsync(t => t.Id == attempt.TestId, cancellationToken);
        var questionIds = attempt.Questions.Select(q => q.QuestionId).ToList();
        var questions = await db.Questions.AsNoTracking().Include(q => q.Options)
            .Where(q => questionIds.Contains(q.Id)).ToListAsync(cancellationToken);
        var visits = await db.QuestionVisits.AsNoTracking().Where(v => v.AttemptId == attempt.Id).ToListAsync(cancellationToken);
        var violations = await db.ViolationEvents.AsNoTracking().Where(v => v.AttemptId == attempt.Id)
            .ToListAsync(cancellationToken);
        var finished = FinishedAttempts(attempt.TestId);
        var cohortRows = await db.AttemptQuestions.AsNoTracking()
            .Where(q => finished.Any(a => a.Id == q.AttemptId && a.Id != attempt.Id))
            .ToListAsync(cancellationToken);
        var cohortCount = await finished.CountAsync(cancellationToken);

        var map = new PseudonymMap(pseudonymizer);
        var request = AttemptAnalysisRequestFactory.Create(job.Id, LanguageCodes.FromContentLanguage(job.Language),
            new AttemptAnalysisSource(attempt, test, questions, visits, violations, cohortRows, cohortCount), map);
        return new PreparedAiRequest(map.ToJson(), (client, ct) => client.SubmitAttemptAnalysisAsync(request, ct));
    }

    private async Task<PreparedAiRequest?> CohortAsync(AiJob job, CancellationToken cancellationToken)
    {
        var test = await db.Tests.IgnoreQueryFilters(QueryFilters.SoftDeleteOnly).AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == job.TargetId, cancellationToken);
        if (test is null)
        {
            return null;
        }

        var attempts = await FinishedAttempts(test.Id).AsNoTracking().Include(a => a.Questions).ToListAsync(cancellationToken);
        var map = new PseudonymMap(pseudonymizer);
        var request = CohortAnalysisRequestFactory.Create(job.Id, LanguageCodes.FromContentLanguage(job.Language),
            new CohortAnalysisSource(test, attempts), map, pseudonymizer);
        return new PreparedAiRequest(map.ToJson(), (client, ct) => client.SubmitCohortAnalysisAsync(request, ct));
    }

    private IQueryable<Attempt> FinishedAttempts(Guid testId) =>
        db.Attempts.Where(a => a.TestId == testId && !a.IsPractice && AttemptStatusRules.Finished.Contains(a.Status));
}
