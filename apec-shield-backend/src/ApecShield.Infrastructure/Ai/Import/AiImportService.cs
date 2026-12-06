using System.Text.Json;
using ApecShield.Application.Common.Auditing;
using ApecShield.Application.Common.Results;
using ApecShield.Application.Features.Ai;
using ApecShield.Domain.Ai;
using ApecShield.Domain.Tests;
using ApecShield.Domain.Modules;
using ApecShield.Infrastructure.Ai.Contracts;
using ApecShield.Infrastructure.Content;
using ApecShield.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ApecShield.Infrastructure.Ai.Import;

/// <summary>
/// <c>POST /ai/import</c>: the teacher must own the test and it must still be editable (Draft, no attempts). The file
/// is verified and stored, the job saved and handed to the background dispatcher — the AI call never happens here.
/// </summary>
internal sealed class AiImportService(
    ApecShieldDbContext db,
    OwnedContent owned,
    AiImportFileStore files,
    AiJobRegistry registry,
    IAuditLogger audit,
    TimeProvider time) : IAiImportService
{
    /// <summary>Same code as the request validation filter, so clients handle both alike.</summary>
    private const string ValidationFailedCode = "VALIDATION_FAILED";

    public async Task<Result<AiJobAcceptedDto>> ImportAsync(AiImportRequest request, AiUpload upload,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(upload);
        if (request.DefaultPoints is < AiImportRequest.MinPoints or > AiImportRequest.MaxPoints)
        {
            return Error.Validation(ValidationFailedCode, [new FieldError("defaultPoints", "OUT_OF_RANGE")]);
        }

        var test = await owned.Tests(ModulePermission.EditContent, includeArchived: false).AsNoTracking()
            .SingleOrDefaultAsync(t => t.Id == request.TestId, cancellationToken);
        if (test is null)
        {
            return Error.NotFound(TestService.NotFoundCode);
        }

        if (test.Status != TestStatus.Draft || await owned.HasAttemptsAsync(test.Id, cancellationToken))
        {
            return Error.Conflict(AiErrors.TestNotEditable, "Questions can be imported into draft tests without attempts only.");
        }

        var teacherId = owned.TeacherId;
        var stored = await files.SaveAsync(teacherId, upload, cancellationToken);
        if (!stored.IsSuccess)
        {
            return stored.Error;
        }

        var language = await db.Users.Where(u => u.Id == teacherId).Select(u => u.PreferredLanguage).SingleAsync(cancellationToken);
        var parameters = new ImportParameters(request.SuggestAnswers, request.DefaultPoints, stored.Value.OriginalFileName);
        var job = AiJob.QueueImport(teacherId, test.Id, stored.Value.Id, JsonSerializer.Serialize(parameters, AiJson.Options),
            language, time.GetUtcNow());
        db.AiJobs.Add(job); // assigns the id the audit record refers to
        audit.Add(AuditActions.AiImportRequested, nameof(AiJob), job.Id.ToString(),
            new { TestId = test.Id, FileId = stored.Value.Id, stored.Value.SizeBytes, stored.Value.DetectedContentType });
        try
        {
            return new AiJobAcceptedDto(await registry.AddAsync(job, cancellationToken));
        }
        catch
        {
            await files.DiscardAsync(stored.Value);
            throw;
        }
    }
}
